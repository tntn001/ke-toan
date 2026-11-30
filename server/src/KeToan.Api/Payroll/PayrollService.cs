using System.Text.Json;
using KeToan.Api.Accounting;
using KeToan.Api.Data;
using KeToan.Domain.Accounting;
using KeToan.Domain.Common;
using KeToan.Domain.Payroll;
using Microsoft.EntityFrameworkCore;

namespace KeToan.Api.Payroll;

public record PayrollLineInput(Guid Id, decimal WorkDays, decimal Bonus, decimal TaxableAllowance, decimal NonTaxableAllowance, decimal OtherDeduction);
public record BookPayrollInput(DateOnly? PostingDate, bool Post = false);

/// <summary>Lập bảng lương tháng, tính lại, và hạch toán chi phí lương, bảo hiểm, thuế TNCN.</summary>
public class PayrollService(AppDbContext db, VoucherService vouchers)
{
    private static DateOnly PeriodEnd(int y, int m) => new DateOnly(y, m, 1).AddMonths(1).AddDays(-1);

    public async Task<PayrollRun> CreateAsync(int year, int month, decimal standardDays, CancellationToken ct)
    {
        if (month is < 1 or > 12) throw new DomainException("Tháng không hợp lệ.");
        if (standardDays is <= 0 or > 31) throw new DomainException("Ngày công chuẩn không hợp lệ.");
        if (await db.PayrollRuns.AnyAsync(r => r.Year == year && r.Month == month, ct))
            throw new DomainException($"Đã có bảng lương tháng {month:D2}/{year}.", "duplicate");
        var employees = (await db.Employees.AsNoTracking().ToListAsync(ct)).Where(e => e.WorksIn(year, month)).OrderBy(e => e.Code).ToList();
        if (employees.Count == 0) throw new DomainException("Không có nhân viên/CTV đang làm việc trong tháng.");
        var run = new PayrollRun { Year = year, Month = month, StandardDays = standardDays };
        foreach (var e in employees)
        {
            run.Lines.Add(new PayrollLine
            {
                EmployeeId = e.Id, EmployeeCode = e.Code, EmployeeName = e.FullName, ContractType = e.ContractType, PitMethod = e.PitMethod,
                ExpenseAccount = e.ExpenseAccount, PayableAccount = e.PayableAccount, PartnerId = e.PartnerId, ProjectId = e.ProjectId,
                BaseSalary = e.BaseSalary, WorkDays = standardDays, TaxableAllowance = e.TaxableAllowance, NonTaxableAllowance = e.NonTaxableAllowance,
                Dependents = e.Dependents, SocialInsurance = e.SocialInsurance, Unemployment = e.UnemploymentApplies(),
                InsuranceSalary = e.InsuranceSalary ?? e.BaseSalary,
            });
        }
        await CalculateAsync(run, ct);
        db.PayrollRuns.Add(run);
        await db.SaveChangesAsync(ct);
        return run;
    }

    public async Task<PayrollRun> UpdateLinesAsync(Guid id, List<PayrollLineInput> input, CancellationToken ct)
    {
        var run = await LoadAsync(id, ct);
        EnsureDraft(run);
        foreach (var i in input)
        {
            var l = run.Lines.FirstOrDefault(x => x.Id == i.Id) ?? throw new DomainException("Dòng lương không thuộc bảng lương này.");
            if (i.WorkDays < 0 || i.Bonus < 0 || i.TaxableAllowance < 0 || i.NonTaxableAllowance < 0 || i.OtherDeduction < 0)
                throw new DomainException($"{l.EmployeeName}: số liệu không được âm.");
            l.WorkDays = i.WorkDays; l.Bonus = i.Bonus; l.TaxableAllowance = i.TaxableAllowance;
            l.NonTaxableAllowance = i.NonTaxableAllowance; l.OtherDeduction = i.OtherDeduction;
        }
        await CalculateAsync(run, ct);
        await db.SaveChangesAsync(ct);
        return run;
    }

    /// <summary>Lấy lại thông tin hợp đồng mới nhất của nhân viên (giữ ngày công, thưởng đã nhập) và tính lại theo tham số hiện hành.</summary>
    public async Task<PayrollRun> RefreshAsync(Guid id, CancellationToken ct)
    {
        var run = await LoadAsync(id, ct);
        EnsureDraft(run);
        var emps = await db.Employees.AsNoTracking().ToDictionaryAsync(e => e.Id, ct);
        foreach (var l in run.Lines)
        {
            if (!emps.TryGetValue(l.EmployeeId, out var e)) continue;
            l.EmployeeName = e.FullName; l.ContractType = e.ContractType; l.PitMethod = e.PitMethod; l.ExpenseAccount = e.ExpenseAccount;
            l.PayableAccount = e.PayableAccount; l.PartnerId = e.PartnerId; l.ProjectId = e.ProjectId; l.BaseSalary = e.BaseSalary;
            l.Dependents = e.Dependents; l.SocialInsurance = e.SocialInsurance; l.Unemployment = e.UnemploymentApplies();
            l.InsuranceSalary = e.InsuranceSalary ?? e.BaseSalary;
        }
        await CalculateAsync(run, ct);
        await db.SaveChangesAsync(ct);
        return run;
    }

    private async Task CalculateAsync(PayrollRun run, CancellationToken ct)
    {
        var region = (await db.CompanySettings.AsNoTracking().FirstAsync(ct)).MinWageRegion;
        var p = await ParamSeeder.ResolveAsync(db, PeriodEnd(run.Year, run.Month), ct);
        foreach (var l in run.Lines) PayrollCalculator.Calculate(l, run.StandardDays, region, p);
        run.ParamsJson = JsonSerializer.Serialize(new
        {
            region, values = p.Values,
            brackets = p.Brackets.Select(b => new { b.Level, b.UpTo, b.Rate }), effectiveFrom = p.Brackets.FirstOrDefault()?.EffectiveFrom,
        });
    }

    /// <summary>
    /// Hạch toán: Nợ TK chi phí / Có TK phải trả (tổng thu nhập); Nợ TK chi phí / Có 3383, 3384, 3386, 3382 (phần công ty đóng);
    /// Nợ TK phải trả / Có 3383, 3384, 3386 (phần người lao động); Nợ TK phải trả / Có 3335 (thuế TNCN khấu trừ).
    /// </summary>
    public async Task<Voucher> BookAsync(Guid id, BookPayrollInput input, CancellationToken ct)
    {
        var run = await LoadAsync(id, ct);
        if (run.VoucherId is not null && await db.Vouchers.AnyAsync(v => v.Id == run.VoucherId, ct))
            throw new DomainException("Bảng lương đã được hạch toán.", "conflict");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var lines = new List<VoucherLineInput>();
        var period = $"tháng {run.Month:D2}/{run.Year}";
        foreach (var l in run.Lines)
        {
            var partner = l.PartnerId ?? await EnsurePartnerAsync(l, ct);
            void Add(string desc, string dr, string cr, decimal amount, bool drPartner, bool crPartner, bool project)
            {
                if (amount > 0) lines.Add(new($"{desc} {period} – {l.EmployeeName}", dr, cr, amount, null,
                    drPartner ? partner : null, crPartner ? partner : null, project ? l.ProjectId : null));
            }
            Add("Lương, phụ cấp", l.ExpenseAccount, l.PayableAccount, l.Gross, false, true, true);
            Add("BHXH công ty đóng", l.ExpenseAccount, "3383", l.ErSocial, false, false, true);
            Add("BHYT công ty đóng", l.ExpenseAccount, "3384", l.ErHealth, false, false, true);
            Add("BHTN công ty đóng", l.ExpenseAccount, "3386", l.ErUnemployment, false, false, true);
            Add("Kinh phí công đoàn", l.ExpenseAccount, "3382", l.ErUnionFee, false, false, true);
            Add("Khấu trừ BHXH", l.PayableAccount, "3383", l.EeSocial, true, false, false);
            Add("Khấu trừ BHYT", l.PayableAccount, "3384", l.EeHealth, true, false, false);
            Add("Khấu trừ BHTN", l.PayableAccount, "3386", l.EeUnemployment, true, false, false);
            Add("Khấu trừ thuế TNCN", l.PayableAccount, "3335", l.Pit, true, false, false);
        }
        if (lines.Count == 0) throw new DomainException("Bảng lương không có số tiền để hạch toán.");
        var v = await vouchers.CreateAsync(new VoucherInput(VoucherType.Payroll, input.PostingDate ?? PeriodEnd(run.Year, run.Month), null,
            $"Hạch toán lương {period}", null, null, null, null, lines, input.Post, "PayrollRun", run.Id), ct);
        run.VoucherId = v.Id;
        run.Status = PayrollStatus.Booked;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return v;
    }

    private async Task<Guid> EnsurePartnerAsync(PayrollLine l, CancellationToken ct)
    {
        var emp = await db.Employees.FirstAsync(e => e.Id == l.EmployeeId, ct);
        var partnerId = await EmployeePartner.EnsureAsync(db, emp, ct);
        l.PartnerId = partnerId;
        return partnerId;
    }

    public async Task<PayrollRun> LoadAsync(Guid id, CancellationToken ct) =>
        await db.PayrollRuns.Include(r => r.Lines.OrderBy(l => l.EmployeeCode)).FirstOrDefaultAsync(r => r.Id == id, ct)
        ?? throw new DomainException("Không tìm thấy bảng lương.", "not_found");

    private static void EnsureDraft(PayrollRun run)
    {
        if (run.Status == PayrollStatus.Booked) throw new DomainException("Bảng lương đã hạch toán. Xóa chứng từ lương trước khi sửa.", "conflict");
    }
}

/// <summary>Mỗi nhân viên/CTV có một đối tượng công nợ (mã = mã nhân viên) để theo dõi TK 334/3388/141.</summary>
public static class EmployeePartner
{
    public static async Task<Guid> EnsureAsync(AppDbContext db, Employee e, CancellationToken ct)
    {
        var kind = e.ContractType == ContractType.Service ? PartnerKind.Contractor : PartnerKind.Employee;
        var p = e.PartnerId is { } id ? await db.Partners.FindAsync([id], ct) : await db.Partners.FirstOrDefaultAsync(x => x.Code == e.Code.ToUpper(), ct);
        if (p is null)
        {
            p = new Partner { Code = e.Code.ToUpperInvariant(), Name = e.FullName, IsOrganization = false };
            db.Partners.Add(p);
        }
        p.Name = e.FullName;
        p.Kinds |= kind;
        p.IdNumber = e.IdNumber;
        p.TaxCode = e.IdNumber is { Length: 12 } ? e.IdNumber : p.TaxCode;
        p.BankAccount = e.BankAccount; p.BankName = e.BankName; p.Email = e.Email; p.Phone = e.Phone;
        e.PartnerId = p.Id;
        await db.SaveChangesAsync(ct);
        return p.Id;
    }
}
