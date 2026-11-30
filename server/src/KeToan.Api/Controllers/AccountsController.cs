using KeToan.Api.Data;
using KeToan.Domain.Accounting;
using KeToan.Domain.Common;
using KeToan.Domain.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace KeToan.Api.Controllers;

public record AccountInput(string Code, string Name, string? ParentCode, BalanceNature? Nature, bool TrackPartner, bool TrackProject, bool IsForeignCurrency, bool IsActive, string? Note);

[ApiController]
[Route("api/accounts")]
public class AccountsController(AppDbContext db) : ControllerBase
{
    [HttpGet]
    [Authorize(Policy = Permissions.ViewAccounting)]
    public async Task<List<Account>> List(CancellationToken ct) =>
        (await db.Accounts.AsNoTracking().ToListAsync(ct)).OrderBy(a => a.Code, StringComparer.Ordinal).ToList();

    /// <summary>Mở tài khoản chi tiết dưới một tài khoản có sẵn (ví dụ 1121 → 11211 theo từng ngân hàng).</summary>
    [HttpPost]
    [Authorize(Policy = Permissions.ManageSettings)]
    public async Task<Account> Create(AccountInput input, CancellationToken ct)
    {
        var code = input.Code.Trim();
        if (await db.Accounts.AnyAsync(a => a.Code == code, ct)) throw new DomainException("Số hiệu tài khoản đã tồn tại.", "duplicate");
        var parent = await db.Accounts.FindAsync([input.ParentCode], ct)
                     ?? throw new DomainException("Phải chọn tài khoản cha. Chỉ được mở chi tiết dưới tài khoản có sẵn.");
        if (!code.StartsWith(parent.Code) || code.Length <= parent.Code.Length)
            throw new DomainException($"Số hiệu tài khoản chi tiết phải bắt đầu bằng {parent.Code} và dài hơn.");
        var used = await db.VoucherLines.AnyAsync(l => l.DebitAccount == parent.Code || l.CreditAccount == parent.Code, ct)
                   || await db.OpeningBalances.AnyAsync(o => o.AccountCode == parent.Code, ct);
        if (used && !parent.HasChildren)
            throw new DomainException($"TK {parent.Code} đã phát sinh số liệu, không thể mở tài khoản con. Chuyển số liệu sang tài khoản khác trước.");
        var a = new Account
        {
            Code = code, Name = input.Name.Trim(), ParentCode = parent.Code, Level = parent.Level + 1,
            Nature = input.Nature ?? parent.Nature, TrackPartner = input.TrackPartner, TrackProject = input.TrackProject,
            IsForeignCurrency = input.IsForeignCurrency, Note = input.Note,
        };
        parent.HasChildren = true;
        db.Accounts.Add(a);
        await db.SaveChangesAsync(ct);
        return a;
    }

    [HttpPut("{code}")]
    [Authorize(Policy = Permissions.ManageSettings)]
    public async Task<Account> Update(string code, AccountInput input, CancellationToken ct)
    {
        var a = await db.Accounts.FindAsync([code], ct) ?? throw new DomainException("Không tìm thấy tài khoản.", "not_found");
        if (!a.IsSystem) a.Name = input.Name.Trim();
        a.TrackPartner = input.TrackPartner;
        a.TrackProject = input.TrackProject;
        a.IsForeignCurrency = input.IsForeignCurrency;
        a.IsActive = input.IsActive;
        a.Note = input.Note;
        if (input.Nature is { } n) a.Nature = n;
        if (a.ParentCode is not null && await db.Accounts.FindAsync([a.ParentCode], ct) is { } parent)
            parent.HasChildren = await db.Accounts.AnyAsync(x => x.ParentCode == parent.Code && x.Code != a.Code && x.IsActive, ct) || a.IsActive;
        await db.SaveChangesAsync(ct);
        return a;
    }

    [HttpDelete("{code}")]
    [Authorize(Policy = Permissions.ManageSettings)]
    public async Task<IActionResult> Delete(string code, CancellationToken ct)
    {
        var a = await db.Accounts.FindAsync([code], ct) ?? throw new DomainException("Không tìm thấy tài khoản.", "not_found");
        if (a.IsSystem) throw new DomainException("Không xóa được tài khoản thuộc danh mục chuẩn. Có thể ngừng sử dụng.");
        if (a.HasChildren) throw new DomainException("Tài khoản còn tài khoản con.");
        if (await db.VoucherLines.AnyAsync(l => l.DebitAccount == code || l.CreditAccount == code, ct)
            || await db.OpeningBalances.AnyAsync(o => o.AccountCode == code, ct))
            throw new DomainException("Tài khoản đã phát sinh số liệu, chỉ có thể ngừng sử dụng.");
        db.Accounts.Remove(a);
        if (a.ParentCode is not null && !await db.Accounts.AnyAsync(x => x.ParentCode == a.ParentCode && x.Code != code, ct))
        {
            var p = await db.Accounts.FindAsync([a.ParentCode], ct);
            if (p is not null) p.HasChildren = false;
        }
        await db.SaveChangesAsync(ct);
        return NoContent();
    }
}
