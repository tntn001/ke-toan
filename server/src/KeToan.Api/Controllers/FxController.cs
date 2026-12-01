using KeToan.Api.Data;
using KeToan.Api.Fx;
using KeToan.Domain.Common;
using KeToan.Domain.Fx;
using KeToan.Domain.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace KeToan.Api.Controllers;

public record ExchangeRateInput(DateOnly Date, string Currency, decimal BuyRate, decimal SellRate, string? Source);
public record FxRevalueInput(DateOnly Date, string Currency, bool Post = false);

/// <summary>Tỷ giá, số dư ngoại tệ, thu/chi ngoại tệ, đánh giá lại.</summary>
[ApiController]
[Route("api/fx")]
public class FxController(AppDbContext db, FxService fx) : ControllerBase
{
    [HttpGet("rates")]
    [Authorize(Policy = Permissions.ViewAccounting)]
    public async Task<List<ExchangeRate>> Rates([FromQuery] string? currency, CancellationToken ct) =>
        await db.ExchangeRates.AsNoTracking().Where(r => currency == null || r.Currency == currency).OrderByDescending(r => r.Date).ThenBy(r => r.Currency).Take(500).ToListAsync(ct);

    [HttpGet("rates/at")]
    [Authorize(Policy = Permissions.ViewAccounting)]
    public async Task<ExchangeRate?> RateAt([FromQuery] string currency, [FromQuery] DateOnly date, CancellationToken ct) =>
        await fx.RateAsync(FxService.NormalizeCurrency(currency), date, ct);

    /// <summary>Thêm hoặc cập nhật tỷ giá của một ngày.</summary>
    [HttpPut("rates")]
    [Authorize(Policy = Permissions.EditAccounting)]
    public async Task<ExchangeRate> SaveRate(ExchangeRateInput i, CancellationToken ct)
    {
        var cur = FxService.NormalizeCurrency(i.Currency);
        if (i.BuyRate <= 0 || i.SellRate <= 0) throw new DomainException("Tỷ giá phải lớn hơn 0.");
        if (i.SellRate < i.BuyRate) throw new DomainException("Tỷ giá bán thường không nhỏ hơn tỷ giá mua. Kiểm tra lại.");
        var r = await db.ExchangeRates.FirstOrDefaultAsync(x => x.Currency == cur && x.Date == i.Date, ct);
        if (r is null) db.ExchangeRates.Add(r = new ExchangeRate { Currency = cur, Date = i.Date });
        r.BuyRate = i.BuyRate; r.SellRate = i.SellRate; r.Source = i.Source?.Trim();
        await db.SaveChangesAsync(ct);
        return r;
    }

    [HttpDelete("rates/{id:guid}")]
    [Authorize(Policy = Permissions.EditAccounting)]
    public async Task<IActionResult> DeleteRate(Guid id, CancellationToken ct)
    {
        var r = await db.ExchangeRates.FindAsync([id], ct) ?? throw new DomainException("Không tìm thấy tỷ giá.", "not_found");
        db.ExchangeRates.Remove(r);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpGet("positions")]
    [Authorize(Policy = Permissions.ViewAccounting)]
    public Task<List<FxPositionRow>> Positions([FromQuery] DateOnly at, [FromQuery] string? currency, CancellationToken ct) =>
        fx.PositionsAsync(at, string.IsNullOrWhiteSpace(currency) ? null : FxService.NormalizeCurrency(currency), ct);

    /// <summary>Xem trước định khoản của nghiệp vụ ngoại tệ (tỷ giá ghi sổ, chênh lệch).</summary>
    [HttpPost("settle/preview")]
    [Authorize(Policy = Permissions.ViewAccounting)]
    public async Task<object> Preview(FxSettleInput i, CancellationToken ct)
    {
        var (lines, d, c) = await fx.PlanAsync(i, ct);
        return new { lines, debitBookRate = d, creditBookRate = c };
    }

    [HttpPost("settle")]
    [Authorize(Policy = Permissions.EditAccounting)]
    public async Task<object> Settle(FxSettleInput i, [FromServices] IAuthorizationService auth, CancellationToken ct)
    {
        if (i.Post && !(await auth.AuthorizeAsync(User, Permissions.PostVouchers)).Succeeded)
            throw new DomainException("Bạn không có quyền ghi sổ.");
        var v = await fx.SettleAsync(i, ct);
        return new { v.Id, v.Number };
    }

    [HttpGet("revaluation")]
    [Authorize(Policy = Permissions.ViewAccounting)]
    public Task<FxRevaluationPreview> RevaluationPreview([FromQuery] DateOnly date, [FromQuery] string currency, CancellationToken ct) =>
        fx.RevaluePreviewAsync(date, currency, ct);

    [HttpPost("revaluation")]
    [Authorize(Policy = Permissions.PostVouchers)]
    public async Task<object> Revalue(FxRevalueInput i, CancellationToken ct)
    {
        var v = await fx.RevalueAsync(i.Date, i.Currency, i.Post, ct);
        return new { v.Id, v.Number };
    }
}
