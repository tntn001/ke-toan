using KeToan.Api.Accounting;
using KeToan.Api.Data;
using KeToan.Domain.Accounting;
using KeToan.Domain.Common;
using KeToan.Domain.Invoices;
using Microsoft.EntityFrameworkCore;

namespace KeToan.Api.Tax;

public record VatRateRow(string Rate, decimal Amount, decimal Tax, int Invoices);

public record VatInvoiceRow(Guid Id, DateOnly IssueDate, string Series, string Number, string PartnerName, string? TaxCode, string Rate, decimal Amount, decimal Tax, string? VoucherNumber);

public record VatQuarterSummary(
    int Year, int Quarter, DateOnly From, DateOnly To,
    decimal CarriedForward,                 // [22] thuế GTGT còn được khấu trừ kỳ trước chuyển sang
    decimal PurchaseValue, decimal InputTax, // [23], [24] theo hóa đơn đầu vào đã hạch toán
    decimal OtherInputTax,                  // thuế đầu vào ghi Nợ 133 ngoài hóa đơn đã nhập (chứng từ tay)
    decimal Deductible,                     // [25]
    List<VatRateRow> Sales, decimal OtherOutputTax, decimal SalesValue, decimal OutputTax, // [26]–[35]
    decimal Revenue,                        // doanh thu 511 trong quý (đối chiếu)
    decimal Payable, decimal CarryNext,     // [40a] / [43]
    bool OffsetDone, Guid? OffsetVoucherId,
    List<VatRateRow> Purchases, List<VatInvoiceRow> PurchaseInvoices, List<VatInvoiceRow> SaleInvoices);

/// <summary>
/// Tổng hợp số liệu thuế GTGT theo quý (phương pháp khấu trừ) để lập tờ khai 01/GTGT trên phần mềm của cơ quan thuế, và bút toán khấu trừ cuối quý.
/// </summary>
public class VatService(AppDbContext db, VoucherService vouchers, LedgerService ledger)
{
    public static (DateOnly From, DateOnly To) Range(int year, int quarter)
    {
        if (quarter is < 1 or > 4) throw new DomainException("Quý không hợp lệ.");
        var from = new DateOnly(year, (quarter - 1) * 3 + 1, 1);
        return (from, from.AddMonths(3).AddDays(-1));
    }

    public async Task<VatQuarterSummary> SummaryAsync(int year, int quarter, CancellationToken ct)
    {
        var (from, to) = Range(year, quarter);
        var posted = db.Vouchers.Where(v => v.Status == VoucherStatus.Posted && v.PostingDate >= from && v.PostingDate <= to);

        async Task<List<VatInvoiceRow>> Invoices(InvoiceDirection dir) =>
            (await db.Invoices.AsNoTracking().Include(i => i.Lines)
                .Where(i => i.Direction == dir && i.Status == InvoiceStatus.Booked && posted.Any(v => v.Id == i.VoucherId))
                .Select(i => new { i, Number = db.Vouchers.Where(v => v.Id == i.VoucherId).Select(v => v.Number).First() })
                .ToListAsync(ct))
            .SelectMany(x => x.i.ByRate().Select(r => new VatInvoiceRow(x.i.Id, x.i.IssueDate, x.i.Series, x.i.Number,
                dir == InvoiceDirection.Purchase ? x.i.SellerName : x.i.BuyerName ?? "", dir == InvoiceDirection.Purchase ? x.i.SellerTaxCode : x.i.BuyerTaxCode,
                r.Rate, Domain.Accounting.PostingRules.RoundVnd(r.Amount * x.i.ExchangeRate), Domain.Accounting.PostingRules.RoundVnd(r.Tax * x.i.ExchangeRate), x.Number)))
            .OrderBy(r => r.IssueDate).ThenBy(r => r.Number).ToList();
        var purchaseInv = await Invoices(InvoiceDirection.Purchase);
        var saleInv = await Invoices(InvoiceDirection.Sale);
        static List<VatRateRow> ByRate(List<VatInvoiceRow> rows) => rows.GroupBy(r => r.Rate).OrderBy(g => g.Key)
            .Select(g => new VatRateRow(g.Key, g.Sum(r => r.Amount), g.Sum(r => r.Tax), g.Select(r => r.Id).Distinct().Count())).ToList();

        // Theo sổ: Nợ 133 trong quý (trừ bút toán khấu trừ), Có 33311 trong quý.
        var lines = db.VoucherLines.Join(posted.Where(v => v.SourceType != "VatOffset"), l => l.VoucherId, v => v.Id, (l, v) => l);
        var ledgerInput = await lines.Where(l => l.DebitAccount.StartsWith("133")).SumAsync(l => l.Amount, ct)
                          - await lines.Where(l => l.CreditAccount.StartsWith("133")).SumAsync(l => l.Amount, ct);
        var ledgerOutput = await lines.Where(l => l.CreditAccount.StartsWith("33311")).SumAsync(l => l.Amount, ct)
                           - await lines.Where(l => l.DebitAccount.StartsWith("33311")).SumAsync(l => l.Amount, ct);
        var inputTax = purchaseInv.Sum(r => r.Tax);
        var outputTax = saleInv.Sum(r => r.Tax);

        // [22]: số dư Nợ 133 đầu quý (đã khấu trừ các quý trước).
        var opening = await ledger.NetBalancesAsync(from.AddDays(-1), ct: ct);
        var carried = Math.Max(0, opening.Where(kv => kv.Key.StartsWith("133")).Sum(kv => kv.Value));

        var movements = await ledger.Movements(to, excludeClosing: true).Where(m => m.Date >= from && m.Account.StartsWith("511")).ToListAsync(ct);
        var revenue = movements.Sum(m => m.Credit - m.Debit);

        var otherInput = ledgerInput - inputTax;
        var otherOutput = ledgerOutput - outputTax;
        var deductible = inputTax + otherInput;
        var totalOutput = outputTax + otherOutput;
        var net = totalOutput - deductible - carried;
        var offset = await db.Vouchers.Where(v => v.SourceType == "VatOffset" && v.PostingDate == to).Select(v => (Guid?)v.Id).FirstOrDefaultAsync(ct);

        return new VatQuarterSummary(year, quarter, from, to, carried, purchaseInv.Sum(r => r.Amount), inputTax, otherInput, deductible,
            ByRate(saleInv), otherOutput, saleInv.Sum(r => r.Amount), totalOutput, revenue,
            Math.Max(0, net), Math.Max(0, -net), offset is not null, offset, ByRate(purchaseInv), purchaseInv, saleInv);
    }

    /// <summary>Bút toán khấu trừ thuế GTGT cuối quý: Nợ 33311 / Có 1331 theo số nhỏ hơn giữa thuế đầu ra và thuế đầu vào được khấu trừ.</summary>
    public async Task<Voucher> OffsetAsync(int year, int quarter, CancellationToken ct)
    {
        var s = await SummaryAsync(year, quarter, ct);
        if (s.OffsetDone) throw new DomainException("Quý này đã có bút toán khấu trừ thuế GTGT.", "conflict");
        var amount = Math.Min(s.OutputTax, s.Deductible + s.CarriedForward);
        if (amount <= 0) throw new DomainException("Không có số thuế để khấu trừ.");
        var balances = await ledger.NetBalancesAsync(s.To, ct: ct);
        var lines = new List<VoucherLineInput>();
        var left = amount;
        foreach (var acc in new[] { "1331", "1332" })
        {
            var bal = Math.Max(0, balances.GetValueOrDefault(acc));
            var take = Math.Min(bal, left);
            if (take > 0) lines.Add(new($"Khấu trừ thuế GTGT quý {quarter}/{year}", "33311", acc, take));
            left -= take;
        }
        if (left > 0) throw new DomainException("Số dư TK 133 không đủ để khấu trừ. Kiểm tra lại số liệu.");
        return await vouchers.CreateAsync(new VoucherInput(VoucherType.General, s.To, null, $"Khấu trừ thuế GTGT quý {quarter}/{year}",
            null, null, null, null, lines, true, "VatOffset", null), ct);
    }
}
