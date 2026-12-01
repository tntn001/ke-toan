using KeToan.Api.Data;
using KeToan.Domain.Accounting;
using KeToan.Domain.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace KeToan.Api.Controllers;

[ApiController]
[Route("api/settings/company")]
public class SettingsController(AppDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<CompanySettings> Get(CancellationToken ct) => await db.CompanySettings.AsNoTracking().FirstAsync(ct);

    [HttpPut]
    [Authorize(Policy = Permissions.ManageSettings)]
    public async Task<CompanySettings> Update(CompanySettings input, CancellationToken ct)
    {
        var s = await db.CompanySettings.FirstAsync(ct);
        s.CompanyName = input.CompanyName.Trim();
        s.TaxCode = input.TaxCode.Trim();
        s.Address = input.Address.Trim();
        s.Director = input.Director?.Trim();
        s.ChiefAccountant = input.ChiefAccountant?.Trim();
        s.VatMethod = input.VatMethod is "TrucTiep" ? "TrucTiep" : "KhauTru";
        s.VatPeriod = input.VatPeriod is "Thang" ? "Thang" : "Quy";
        s.StartDate = input.StartDate;
        s.MinWageRegion = Math.Clamp(input.MinWageRegion, 1, 4);
        await db.SaveChangesAsync(ct);
        return s;
    }
}
