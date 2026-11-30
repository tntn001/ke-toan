using KeToan.Api.Data;
using KeToan.Api.Infrastructure;
using KeToan.Api.Payroll;
using KeToan.Domain.Common;
using KeToan.Domain.Identity;
using KeToan.Domain.Payroll;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace KeToan.Api.Controllers;

public record CreatePayrollInput(int Year, int Month, decimal StandardDays);

[ApiController]
[Route("api/payroll")]
public class PayrollController(AppDbContext db, PayrollService service) : ControllerBase
{
    [HttpGet]
    [Authorize(Policy = Permissions.ViewPayroll)]
    public async Task<IEnumerable<object>> List([FromQuery] int? year, CancellationToken ct)
    {
        var q = db.PayrollRuns.AsNoTracking();
        if (year is { } y) q = q.Where(r => r.Year == y);
        return await q.OrderByDescending(r => r.Year).ThenByDescending(r => r.Month).Select(r => new
        {
            r.Id, r.Year, r.Month, r.StandardDays, r.Status, r.VoucherId, employees = r.Lines.Count,
            gross = r.Lines.Sum(l => l.Gross), netPay = r.Lines.Sum(l => l.NetPay), pit = r.Lines.Sum(l => l.Pit),
            insurance = r.Lines.Sum(l => l.EeSocial + l.EeHealth + l.EeUnemployment + l.ErSocial + l.ErHealth + l.ErUnemployment),
        }).ToListAsync(ct);
    }

    [HttpGet("{id:guid}")]
    [Authorize(Policy = Permissions.ViewPayroll)]
    public async Task<PayrollRun> Get(Guid id, CancellationToken ct) => await service.LoadAsync(id, ct);

    [HttpPost]
    [Authorize(Policy = Permissions.EditPayroll)]
    public Task<PayrollRun> Create(CreatePayrollInput i, CancellationToken ct) => service.CreateAsync(i.Year, i.Month, i.StandardDays, ct);

    [HttpPut("{id:guid}/lines")]
    [Authorize(Policy = Permissions.EditPayroll)]
    public Task<PayrollRun> UpdateLines(Guid id, List<PayrollLineInput> input, CancellationToken ct) => service.UpdateLinesAsync(id, input, ct);

    [HttpPost("{id:guid}/refresh")]
    [Authorize(Policy = Permissions.EditPayroll)]
    public Task<PayrollRun> Refresh(Guid id, CancellationToken ct) => service.RefreshAsync(id, ct);

    [HttpPost("{id:guid}/book")]
    [Authorize(Policy = Permissions.EditAccounting)]
    public async Task<object> Book(Guid id, BookPayrollInput input, CancellationToken ct)
    {
        if (input.Post && !User.IsInRole(nameof(Role.Admin)) && !User.IsInRole(nameof(Role.ChiefAccountant)) && !User.IsInRole(nameof(Role.Accountant)))
            throw new DomainException("Bạn không có quyền ghi sổ.");
        var v = await service.BookAsync(id, input, ct);
        return new { v.Id, v.Number };
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = Permissions.EditPayroll)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var run = await service.LoadAsync(id, ct);
        if (run.Status == PayrollStatus.Booked) throw new DomainException("Bảng lương đã hạch toán. Xóa chứng từ lương trước.", "conflict");
        db.PayrollRuns.Remove(run);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpGet("{id:guid}/excel")]
    [Authorize(Policy = Permissions.ViewPayroll)]
    public async Task<IActionResult> Excel(Guid id, CancellationToken ct)
    {
        var r = await service.LoadAsync(id, ct);
        return ExcelExport.File($"BangLuong_{r.Year}{r.Month:D2}.xlsx", $"BẢNG LƯƠNG THÁNG {r.Month:D2}/{r.Year}", $"Ngày công chuẩn: {r.StandardDays:0.#}", r.Lines,
            new ExcelColumn<PayrollLine>("Mã", l => l.EmployeeCode, Width: 10), new("Họ tên", l => l.EmployeeName, Width: 24),
            new("Lương thỏa thuận", l => l.BaseSalary, true), new("Ngày công", l => l.WorkDays, Width: 9), new("Lương theo công", l => l.Salary, true),
            new("Phụ cấp chịu thuế", l => l.TaxableAllowance, true), new("Phụ cấp không chịu thuế", l => l.NonTaxableAllowance, true),
            new("Thưởng", l => l.Bonus, true), new("Tổng thu nhập", l => l.Gross, true), new("Lương đóng BH", l => l.InsuranceBase, true),
            new("BHXH (NLĐ)", l => l.EeSocial, true), new("BHYT (NLĐ)", l => l.EeHealth, true), new("BHTN (NLĐ)", l => l.EeUnemployment, true),
            new("Giảm trừ gia cảnh", l => l.FamilyDeduction, true), new("Thu nhập tính thuế", l => l.AssessableIncome, true),
            new("Thuế TNCN", l => l.Pit, true), new("Khấu trừ khác", l => l.OtherDeduction, true), new("Thực lĩnh", l => l.NetPay, true),
            new("BHXH (Cty)", l => l.ErSocial, true), new("BHYT (Cty)", l => l.ErHealth, true), new("BHTN (Cty)", l => l.ErUnemployment, true),
            new("KPCĐ (Cty)", l => l.ErUnionFee, true));
    }
}
