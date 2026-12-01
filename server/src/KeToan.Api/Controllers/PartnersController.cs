using KeToan.Api.Data;
using KeToan.Domain.Accounting;
using KeToan.Domain.Common;
using KeToan.Domain.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace KeToan.Api.Controllers;

public record PartnerInput(string Code, string Name, PartnerKind Kinds, bool IsOrganization, string? TaxCode, string? IdNumber,
    string? Address, string? Email, string? Phone, string? BankAccount, string? BankName, string? Country, bool IsActive = true);

[ApiController]
[Route("api/partners")]
public class PartnersController(AppDbContext db) : ControllerBase
{
    [HttpGet]
    [Authorize(Policy = Permissions.ViewAccounting)]
    public async Task<List<Partner>> List([FromQuery] PartnerKind? kind, [FromQuery] string? q, CancellationToken ct)
    {
        var query = db.Partners.AsNoTracking();
        if (kind is { } k && k != PartnerKind.None) query = query.Where(p => (p.Kinds & k) != 0);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var s = q.Trim().ToLower();
            query = query.Where(p => p.Code.ToLower().Contains(s) || p.Name.ToLower().Contains(s) || (p.TaxCode != null && p.TaxCode.Contains(s)));
        }
        return await query.OrderBy(p => p.Code).ToListAsync(ct);
    }

    [HttpPost]
    [Authorize(Policy = Permissions.EditAccounting)]
    public async Task<Partner> Create(PartnerInput input, CancellationToken ct)
    {
        var p = new Partner { Code = "", Name = "" };
        await ApplyAsync(p, input, ct);
        db.Partners.Add(p);
        await db.SaveChangesAsync(ct);
        return p;
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = Permissions.EditAccounting)]
    public async Task<Partner> Update(Guid id, PartnerInput input, CancellationToken ct)
    {
        var p = await db.Partners.FindAsync([id], ct) ?? throw new DomainException("Không tìm thấy đối tượng.", "not_found");
        await ApplyAsync(p, input, ct);
        await db.SaveChangesAsync(ct);
        return p;
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = Permissions.EditAccounting)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var p = await db.Partners.FindAsync([id], ct) ?? throw new DomainException("Không tìm thấy đối tượng.", "not_found");
        if (await db.VoucherLines.AnyAsync(l => l.DebitPartnerId == id || l.CreditPartnerId == id, ct)
            || await db.OpeningBalances.AnyAsync(o => o.PartnerId == id, ct))
            throw new DomainException("Đối tượng đã phát sinh chứng từ, chỉ có thể ngừng theo dõi.");
        db.Partners.Remove(p);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    private async Task ApplyAsync(Partner p, PartnerInput i, CancellationToken ct)
    {
        var code = i.Code.Trim().ToUpperInvariant();
        if (code.Length == 0 || string.IsNullOrWhiteSpace(i.Name)) throw new DomainException("Cần nhập mã và tên đối tượng.");
        if (await db.Partners.AnyAsync(x => x.Code == code && x.Id != p.Id, ct)) throw new DomainException($"Mã {code} đã tồn tại.", "duplicate");
        var tax = string.IsNullOrWhiteSpace(i.TaxCode) ? null : i.TaxCode.Trim().Replace(" ", "");
        if (tax is not null && !TaxCodes.IsValidFormat(tax)) throw new DomainException("Mã số thuế không đúng định dạng (10 số, hoặc 10 số-3 số, hoặc 12 số CCCD).");
        p.Code = code; p.Name = i.Name.Trim(); p.Kinds = i.Kinds; p.IsOrganization = i.IsOrganization;
        p.TaxCode = tax; p.IdNumber = i.IdNumber?.Trim(); p.Address = i.Address?.Trim(); p.Email = i.Email?.Trim();
        p.Phone = i.Phone?.Trim(); p.BankAccount = i.BankAccount?.Trim(); p.BankName = i.BankName?.Trim();
        p.Country = string.IsNullOrWhiteSpace(i.Country) ? "VN" : i.Country.Trim().ToUpperInvariant(); p.IsActive = i.IsActive;
    }
}
