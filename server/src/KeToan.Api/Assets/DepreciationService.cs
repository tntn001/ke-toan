using KeToan.Api.Accounting;
using KeToan.Api.Data;
using KeToan.Domain.Accounting;
using KeToan.Domain.Assets;
using KeToan.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace KeToan.Api.Assets;

public record DepreciationPreviewRow(Guid AssetId, string Code, string Name, AssetKind Kind, string DebitAccount, string CreditAccount, decimal Amount, decimal AccumulatedAfter, decimal Remaining);

/// <summary>Trích khấu hao TSCĐ và phân bổ chi phí trả trước hằng tháng, lập một chứng từ KH cho cả tháng.</summary>
public class DepreciationService(AppDbContext db, VoucherService vouchers)
{
    public async Task<List<DepreciationPreviewRow>> PreviewAsync(int year, int month, CancellationToken ct)
    {
        if (month is < 1 or > 12) throw new DomainException("Tháng không hợp lệ.");
        var assets = await db.Assets.AsNoTracking().OrderBy(a => a.Code).ToListAsync(ct);
        var done = await db.DepreciationEntries.AsNoTracking().ToListAsync(ct);
        var rows = new List<DepreciationPreviewRow>();
        foreach (var a in assets)
        {
            if (done.Any(d => d.AssetId == a.Id && d.Year == year && d.Month == month)) continue;
            var before = a.OpeningAccumulated + done.Where(d => d.AssetId == a.Id && (d.Year < year || (d.Year == year && d.Month < month))).Sum(d => d.Amount);
            var amount = Depreciation.ForMonth(a, year, month, before);
            if (amount <= 0) continue;
            rows.Add(new(a.Id, a.Code, a.Name, a.Kind, a.ExpenseAccount, a.CreditAccount, amount, before + amount, a.Cost - before - amount));
        }
        return rows;
    }

    public async Task<Voucher> RunAsync(int year, int month, bool post, CancellationToken ct)
    {
        var rows = await PreviewAsync(year, month, ct);
        if (rows.Count == 0) throw new DomainException($"Không có tài sản cần khấu hao/phân bổ tháng {month:D2}/{year}.");
        var assets = await db.Assets.AsNoTracking().ToDictionaryAsync(a => a.Id, ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var end = new DateOnly(year, month, 1).AddMonths(1).AddDays(-1);
        var lines = rows.Select(r => new VoucherLineInput(
            $"{(r.Kind == AssetKind.FixedAsset ? "Khấu hao" : "Phân bổ")} {r.Code} {r.Name} tháng {month:D2}/{year}",
            r.DebitAccount, r.CreditAccount, r.Amount, null, null, null, assets[r.AssetId].ProjectId)).ToList();
        var v = await vouchers.CreateAsync(new VoucherInput(VoucherType.Depreciation, end, null,
            $"Khấu hao TSCĐ, phân bổ chi phí tháng {month:D2}/{year}", null, null, null, null, lines, post, "Depreciation", null), ct);
        db.DepreciationEntries.AddRange(rows.Select(r => new DepreciationEntry { AssetId = r.AssetId, Year = year, Month = month, Amount = r.Amount, VoucherId = v.Id }));
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return v;
    }
}
