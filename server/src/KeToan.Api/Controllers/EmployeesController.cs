using KeToan.Api.Data;
using KeToan.Api.Payroll;
using KeToan.Domain.Common;
using KeToan.Domain.Identity;
using KeToan.Domain.Payroll;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace KeToan.Api.Controllers;

public record EmployeeInput(
    string Code, string FullName, string? IdNumber, string? SocialInsuranceNo, DateOnly? BirthDate, string? Email, string? Phone,
    string? BankAccount, string? BankName, string? Position, ContractType ContractType, string? ContractNo, DateOnly StartDate, DateOnly? EndDate,
    decimal BaseSalary, decimal? InsuranceSalary, decimal TaxableAllowance, decimal NonTaxableAllowance, int Dependents,
    bool SocialInsurance, bool? Unemployment, PitMethod PitMethod, string ExpenseAccount, string PayableAccount, Guid? ProjectId, bool IsActive, string? Note);

[ApiController]
[Route("api/employees")]
public class EmployeesController(AppDbContext db) : ControllerBase
{
    [HttpGet]
    [Authorize(Policy = Permissions.ViewPayroll)]
    public async Task<IEnumerable<object>> List(CancellationToken ct) =>
        (await db.Employees.AsNoTracking().OrderBy(e => e.Code).ToListAsync(ct)).Select(e => new { employee = e, unemploymentApplies = e.UnemploymentApplies() });

    [HttpPost]
    [Authorize(Policy = Permissions.EditPayroll)]
    public async Task<Employee> Create(EmployeeInput i, CancellationToken ct)
    {
        var e = new Employee { Code = "", FullName = "" };
        await ApplyAsync(e, i, ct);
        db.Employees.Add(e);
        await db.SaveChangesAsync(ct);
        await EmployeePartner.EnsureAsync(db, e, ct);
        return e;
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = Permissions.EditPayroll)]
    public async Task<Employee> Update(Guid id, EmployeeInput i, CancellationToken ct)
    {
        var e = await db.Employees.FindAsync([id], ct) ?? throw new DomainException("Không tìm thấy nhân viên.", "not_found");
        await ApplyAsync(e, i, ct);
        await db.SaveChangesAsync(ct);
        await EmployeePartner.EnsureAsync(db, e, ct);
        return e;
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = Permissions.EditPayroll)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var e = await db.Employees.FindAsync([id], ct) ?? throw new DomainException("Không tìm thấy nhân viên.", "not_found");
        if (await db.PayrollLines.AnyAsync(l => l.EmployeeId == id, ct)) throw new DomainException("Nhân viên đã có trong bảng lương, chỉ có thể ngừng theo dõi.");
        db.Employees.Remove(e);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    private async Task ApplyAsync(Employee e, EmployeeInput i, CancellationToken ct)
    {
        var code = i.Code.Trim().ToUpperInvariant();
        if (code.Length == 0 || string.IsNullOrWhiteSpace(i.FullName)) throw new DomainException("Cần nhập mã và họ tên.");
        if (await db.Employees.AnyAsync(x => x.Code == code && x.Id != e.Id, ct)) throw new DomainException($"Mã {code} đã tồn tại.", "duplicate");
        if (i.EndDate is { } end && end < i.StartDate) throw new DomainException("Ngày kết thúc trước ngày bắt đầu.");
        if (i.BaseSalary < 0 || i.InsuranceSalary < 0 || i.TaxableAllowance < 0 || i.NonTaxableAllowance < 0 || i.Dependents < 0)
            throw new DomainException("Số liệu lương không được âm.");
        if (i.IdNumber is { Length: > 0 } id && !System.Text.RegularExpressions.Regex.IsMatch(id, "^[0-9]{12}$"))
            throw new DomainException("Số CCCD phải gồm 12 chữ số.");
        foreach (var acc in new[] { i.ExpenseAccount, i.PayableAccount })
        {
            var a = await db.Accounts.FindAsync([acc], ct) ?? throw new DomainException($"TK {acc} không tồn tại.");
            if (a.HasChildren || !a.IsActive) throw new DomainException($"TK {acc} không hạch toán được (có TK con hoặc ngừng dùng).");
        }
        e.Code = code; e.FullName = i.FullName.Trim(); e.IdNumber = i.IdNumber?.Trim(); e.SocialInsuranceNo = i.SocialInsuranceNo?.Trim();
        e.BirthDate = i.BirthDate; e.Email = i.Email?.Trim(); e.Phone = i.Phone?.Trim(); e.BankAccount = i.BankAccount?.Trim(); e.BankName = i.BankName?.Trim();
        e.Position = i.Position?.Trim(); e.ContractType = i.ContractType; e.ContractNo = i.ContractNo?.Trim(); e.StartDate = i.StartDate; e.EndDate = i.EndDate;
        e.BaseSalary = i.BaseSalary; e.InsuranceSalary = i.InsuranceSalary; e.TaxableAllowance = i.TaxableAllowance; e.NonTaxableAllowance = i.NonTaxableAllowance;
        e.Dependents = i.Dependents; e.SocialInsurance = i.SocialInsurance; e.Unemployment = i.Unemployment; e.PitMethod = i.PitMethod;
        e.ExpenseAccount = i.ExpenseAccount; e.PayableAccount = i.PayableAccount; e.ProjectId = i.ProjectId; e.IsActive = i.IsActive; e.Note = i.Note;
    }
}
