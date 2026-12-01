using KeToan.Api.Auth;
using KeToan.Api.Data;
using KeToan.Domain.Accounting;
using KeToan.Domain.Common;
using KeToan.Domain.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace KeToan.Api.Controllers;

[ApiController]
[Route("api/periods")]
public class PeriodsController(AppDbContext db, ICurrentUser user, TimeProvider clock) : ControllerBase
{
    [HttpGet("{year:int}")]
    [Authorize(Policy = Permissions.ViewAccounting)]
    public async Task<IEnumerable<object>> Year(int year, CancellationToken ct)
    {
        var rows = await db.FiscalPeriods.Where(p => p.Year == year).ToDictionaryAsync(p => p.Month, ct);
        var counts = await db.Vouchers.Where(v => v.PostingDate.Year == year)
            .GroupBy(v => new { v.PostingDate.Month, v.Status }).Select(g => new { g.Key.Month, g.Key.Status, N = g.Count() }).ToListAsync(ct);
        return Enumerable.Range(1, 12).Select(m => new
        {
            year, month = m,
            status = rows.TryGetValue(m, out var p) ? p.Status : PeriodStatus.Open,
            lockedAt = rows.TryGetValue(m, out var p2) ? p2.LockedAt : null,
            posted = counts.Where(c => c.Month == m && c.Status == VoucherStatus.Posted).Sum(c => c.N),
            drafts = counts.Where(c => c.Month == m && c.Status == VoucherStatus.Draft).Sum(c => c.N),
        });
    }

    [HttpPost("{year:int}/{month:int}/lock")]
    [Authorize(Policy = Permissions.LockPeriods)]
    public async Task<IActionResult> Lock(int year, int month, CancellationToken ct)
    {
        if (month is < 1 or > 12) throw new DomainException("Tháng không hợp lệ.");
        var drafts = await db.Vouchers.CountAsync(v => v.PostingDate.Year == year && v.PostingDate.Month == month && v.Status == VoucherStatus.Draft, ct);
        if (drafts > 0) throw new DomainException($"Còn {drafts} chứng từ chưa ghi sổ trong kỳ {month:D2}/{year}. Ghi sổ hoặc xóa trước khi khóa.", "conflict");
        var p = await db.FiscalPeriods.FindAsync([year, month], ct);
        if (p is null) { p = new FiscalPeriod { Year = year, Month = month }; db.FiscalPeriods.Add(p); }
        p.Status = PeriodStatus.Locked;
        p.LockedAt = clock.GetUtcNow();
        p.LockedBy = user.UserId;
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpPost("{year:int}/{month:int}/unlock")]
    [Authorize(Policy = Permissions.LockPeriods)]
    public async Task<IActionResult> Unlock(int year, int month, CancellationToken ct)
    {
        var p = await db.FiscalPeriods.FindAsync([year, month], ct);
        if (p is not null)
        {
            p.Status = PeriodStatus.Open;
            p.LockedAt = null;
            p.LockedBy = null;
            await db.SaveChangesAsync(ct);
        }
        return NoContent();
    }
}
