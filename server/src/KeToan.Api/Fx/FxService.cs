using KeToan.Api.Accounting;
using KeToan.Api.Data;
using KeToan.Domain.Accounting;
using KeToan.Domain.Common;
using KeToan.Domain.Fx;
using Microsoft.EntityFrameworkCore;

namespace KeToan.Api.Fx;

public record FxPositionRow(string Account, string AccountName, Guid? PartnerId, string? PartnerCode, string? PartnerName, string Currency, decimal Fc, decimal Vnd, decimal? BookRate);

public record FxSettleInput(
    VoucherType Type, DateOnly Date, string Description, string Currency, decimal AmountFc, decimal Rate,
    string DebitAccount, Guid? DebitPartnerId, string CreditAccount, Guid? CreditPartnerId, Guid? ProjectId, bool Post = false);

public record FxRevaluationRow(string Account, Guid? PartnerId, string? PartnerName, decimal Fc, decimal Vnd, decimal Rate, decimal Revalued, decimal Diff);
public record FxRevaluationPreview(DateOnly Date, string Currency, decimal BuyRate, decimal SellRate, List<FxRevaluationRow> Rows, decimal Gain, decimal Loss, bool Done);

/// <summary>
/// Ngoại tệ: số dư nguyên tệ theo khoản mục, tỷ giá ghi sổ bình quân gia quyền, nghiệp vụ thu/chi ngoại tệ có chênh lệch tỷ giá,
/// đánh giá lại số dư cuối kỳ (413 → 515/635).
/// </summary>
public class FxService(AppDbContext db, VoucherService vouchers)
{
    public async Task<List<FxPositionRow>> PositionsAsync(DateOnly at, string? currency, CancellationToken ct)
    {
        var accounts = await db.Accounts.AsNoTracking().ToDictionaryAsync(a => a.Code, ct);
        var monetary = accounts.Values.Where(FxRules.IsMonetary).Select(a => a.Code).ToHashSet();
        var map = new Dictionary<(string, Guid?, string), (decimal Fc, decimal Vnd)>();
        void Add(string acc, Guid? partner, string cur, decimal fc, decimal vnd)
        {
            if (!monetary.Contains(acc) || (currency is not null && cur != currency)) return;
            var k = (acc, partner, cur);
            var v = map.GetValueOrDefault(k);
            map[k] = (v.Fc + fc, v.Vnd + vnd);
        }

        foreach (var o in await db.OpeningBalances.AsNoTracking().Where(o => o.Currency != null).ToListAsync(ct))
            Add(o.AccountCode, o.PartnerId, o.Currency!, (o.DebitFc ?? 0) - (o.CreditFc ?? 0), o.Debit - o.Credit);

        var lines = await db.VoucherLines.AsNoTracking()
            .Join(db.Vouchers.Where(v => v.Status == VoucherStatus.Posted && v.Currency != "VND" && v.PostingDate <= at), l => l.VoucherId, v => v.Id,
                (l, v) => new { l.DebitAccount, l.DebitPartnerId, l.CreditAccount, l.CreditPartnerId, l.Amount, l.AmountFc, v.Currency })
            .ToListAsync(ct);
        foreach (var l in lines)
        {
            Add(l.DebitAccount, l.DebitPartnerId, l.Currency, l.AmountFc ?? 0, l.Amount);
            Add(l.CreditAccount, l.CreditPartnerId, l.Currency, -(l.AmountFc ?? 0), -l.Amount);
        }

        var partnerIds = map.Keys.Where(k => k.Item2 != null).Select(k => k.Item2!.Value).Distinct().ToList();
        var partners = await db.Partners.AsNoTracking().Where(p => partnerIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, ct);
        return map.Where(kv => kv.Value.Fc != 0 || kv.Value.Vnd != 0)
            .Select(kv =>
            {
                var (acc, pid, cur) = kv.Key;
                var p = pid is { } id ? partners.GetValueOrDefault(id) : null;
                var pos = new FxPosition(acc, pid, cur, kv.Value.Fc, kv.Value.Vnd);
                return new FxPositionRow(acc, accounts[acc].Name, pid, p?.Code, p?.Name, cur, pos.Fc, pos.Vnd, pos.BookRate);
            })
            .OrderBy(r => r.Currency).ThenBy(r => r.Account).ThenBy(r => r.PartnerCode).ToList();
    }

    public async Task<ExchangeRate?> RateAsync(string currency, DateOnly at, CancellationToken ct) =>
        await db.ExchangeRates.AsNoTracking().Where(r => r.Currency == currency && r.Date <= at).OrderByDescending(r => r.Date).FirstOrDefaultAsync(ct);

    public async Task<(List<FxLine> Lines, decimal? DebitBookRate, decimal? CreditBookRate)> PlanAsync(FxSettleInput i, CancellationToken ct)
    {
        var currency = NormalizeCurrency(i.Currency);
        var accounts = await db.Accounts.AsNoTracking().Where(a => a.Code == i.DebitAccount || a.Code == i.CreditAccount).ToDictionaryAsync(a => a.Code, ct);
        var dAcc = accounts.GetValueOrDefault(i.DebitAccount) ?? throw new DomainException($"TK {i.DebitAccount} không tồn tại.");
        var cAcc = accounts.GetValueOrDefault(i.CreditAccount) ?? throw new DomainException($"TK {i.CreditAccount} không tồn tại.");
        if (dAcc.TrackPartner && i.DebitPartnerId is null) throw new DomainException($"Chọn đối tượng cho TK {dAcc.Code} (bên Nợ).");
        if (cAcc.TrackPartner && i.CreditPartnerId is null) throw new DomainException($"Chọn đối tượng cho TK {cAcc.Code} (bên Có).");
        var positions = await PositionsAsync(i.Date, currency, ct);
        decimal? Book(Account a, Guid? partner) =>
            positions.FirstOrDefault(p => p.Account == a.Code && p.PartnerId == (a.TrackPartner ? partner : null))?.BookRate;
        var dBook = Book(dAcc, i.DebitPartnerId);
        var cBook = Book(cAcc, i.CreditPartnerId);
        var lines = FxRules.Settle(i.AmountFc, i.Rate,
            (dAcc.Code, i.DebitPartnerId, FxRules.Kind(dAcc), dBook),
            (cAcc.Code, i.CreditPartnerId, FxRules.Kind(cAcc), cBook), i.Description.Trim());
        return (lines, dBook, cBook);
    }

    public async Task<Voucher> SettleAsync(FxSettleInput i, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(i.Description)) throw new DomainException("Nhập diễn giải.");
        var (lines, _, _) = await PlanAsync(i, ct);
        return await vouchers.CreateAsync(new VoucherInput(i.Type, i.Date, null, i.Description, i.DebitPartnerId ?? i.CreditPartnerId, null,
            NormalizeCurrency(i.Currency), i.Rate,
            lines.Select(l => new VoucherLineInput(l.Note, l.Debit, l.Credit, l.Amount, l.AmountFc, l.DebitPartner, l.CreditPartner, i.ProjectId)).ToList(),
            i.Post, "FxSettlement"), ct);
    }

    public async Task<FxRevaluationPreview> RevaluePreviewAsync(DateOnly date, string currency, CancellationToken ct)
    {
        currency = NormalizeCurrency(currency);
        var rate = await db.ExchangeRates.AsNoTracking().FirstOrDefaultAsync(r => r.Currency == currency && r.Date == date, ct)
                   ?? throw new DomainException($"Chưa có tỷ giá {currency} ngày {date:dd/MM/yyyy}. Nhập tỷ giá mua, bán của ngân hàng tại ngày đánh giá.");
        var rows = (await PositionsAsync(date, currency, ct)).Select(p =>
        {
            var (r, revalued, diff) = FxRules.Revalue(new FxPosition(p.Account, p.PartnerId, p.Currency, p.Fc, p.Vnd), rate.BuyRate, rate.SellRate);
            return new FxRevaluationRow(p.Account, p.PartnerId, p.PartnerName, p.Fc, p.Vnd, r, revalued, diff);
        }).Where(r => r.Diff != 0).ToList();
        var done = await db.Vouchers.AnyAsync(v => v.SourceType == "FxRevaluation" && v.PostingDate == date && v.Currency == currency, ct);
        return new(date, currency, rate.BuyRate, rate.SellRate, rows, rows.Where(r => r.Diff > 0).Sum(r => r.Diff), -rows.Where(r => r.Diff < 0).Sum(r => r.Diff), done);
    }

    public async Task<Voucher> RevalueAsync(DateOnly date, string currency, bool post, CancellationToken ct)
    {
        var p = await RevaluePreviewAsync(date, currency, ct);
        if (p.Done) throw new DomainException($"Đã đánh giá lại {p.Currency} ngày {date:dd/MM/yyyy}. Xóa chứng từ cũ nếu cần đánh giá lại.", "conflict");
        if (p.Rows.Count == 0) throw new DomainException("Không có chênh lệch tỷ giá cần đánh giá lại.");
        var lines = new List<VoucherLineInput>();
        foreach (var r in p.Rows)
        {
            var desc = $"Đánh giá lại {r.Account} {r.PartnerName} {r.Fc:N2} {p.Currency} theo tỷ giá {r.Rate:N0}".Replace("  ", " ");
            lines.Add(r.Diff > 0
                ? new VoucherLineInput(desc, r.Account, FxRules.RevaluationAccount, r.Diff, 0, r.PartnerId, null)
                : new VoucherLineInput(desc, FxRules.RevaluationAccount, r.Account, -r.Diff, 0, null, r.PartnerId));
        }
        // Kết chuyển chênh lệch đánh giá lại (413) sang doanh thu / chi phí tài chính.
        var net = p.Gain - p.Loss;
        if (net > 0) lines.Add(new VoucherLineInput("Kết chuyển lãi chênh lệch tỷ giá đánh giá lại", FxRules.RevaluationAccount, FxRules.GainAccount, net, 0));
        if (net < 0) lines.Add(new VoucherLineInput("Kết chuyển lỗ chênh lệch tỷ giá đánh giá lại", FxRules.LossAccount, FxRules.RevaluationAccount, -net, 0));
        return await vouchers.CreateAsync(new VoucherInput(VoucherType.FxRevaluation, date, null,
            $"Đánh giá lại số dư {p.Currency} ngày {date:dd/MM/yyyy} (mua {p.BuyRate:N0}, bán {p.SellRate:N0})", null, null, p.Currency, p.BuyRate,
            lines, post, "FxRevaluation"), ct);
    }

    public static string NormalizeCurrency(string? c)
    {
        var s = (c ?? "").Trim().ToUpperInvariant();
        if (s.Length != 3 || !s.All(char.IsAsciiLetterUpper) || s == "VND") throw new DomainException("Loại ngoại tệ không hợp lệ (ví dụ USD).");
        return s;
    }
}
