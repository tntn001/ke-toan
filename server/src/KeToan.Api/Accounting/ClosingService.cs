using KeToan.Api.Data;
using KeToan.Domain.Accounting;
using KeToan.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace KeToan.Api.Accounting;

/// <summary>
/// Kết chuyển cuối kỳ để xác định kết quả kinh doanh (TK 911) và lợi nhuận chưa phân phối (TK 4212):
///  1. 521 → 511 (giảm trừ doanh thu)
///  2. Doanh thu, thu nhập (511, 515, 711) → 911
///  3. Chi phí (632, 635, 641, 642, 811, 821) → 911
///  4. 911 → 4212 (lãi: Có 4212; lỗ: Nợ 4212)
/// Chi phí 621/622/623/627 được kết chuyển sang 154 trước, rồi giá vốn dịch vụ hạch toán 154 → 632 theo thực tế.
/// </summary>
public class ClosingService(AppDbContext db, LedgerService ledger, VoucherService vouchers)
{
    public const string ResultAccount = "911";
    public const string RetainedEarnings = "4212";

    public async Task<List<VoucherLineInput>> PreviewAsync(int year, int month, CancellationToken ct = default)
    {
        var (_, to) = Period(year, month);
        var leaves = await db.Accounts.Where(a => !a.HasChildren).Select(a => a.Code).ToListAsync(ct);
        // Cumulative balances up to period end, including earlier closing vouchers: whatever is left on a
        // result account is exactly what has not been closed yet (works for monthly or year-end-only closing).
        var bal = await ledger.NetBalancesAsync(to, ct: ct);
        decimal B(string code) => bal.GetValueOrDefault(code);
        IEnumerable<string> Under(params string[] prefixes) => leaves.Where(c => prefixes.Any(p => c.StartsWith(p))).OrderBy(c => c, StringComparer.Ordinal);

        var lines = new List<VoucherLineInput>();
        void Add(string desc, string dr, string cr, decimal amount)
        {
            amount = decimal.Round(amount, 0);
            if (amount > 0) lines.Add(new(desc, dr, cr, amount));
            else if (amount < 0) lines.Add(new(desc, cr, dr, -amount));
        }

        // 0. Production cost → 154 (only if used)
        var wip = Under("154").FirstOrDefault();
        if (wip is not null)
            foreach (var c in Under("621", "622", "623", "627")) Add($"Kết chuyển chi phí {c} sang {wip}", wip, c, B(c));

        // 1. Revenue deductions 521 → 511 (to the first 511 leaf)
        var rev = Under("511").FirstOrDefault();
        var deductions = Under("521").Sum(B);
        if (rev is not null)
            foreach (var c in Under("521")) Add($"Kết chuyển giảm trừ doanh thu {c}", rev, c, B(c));

        // 2. Revenues (credit balances; net shown as negative debit) → 911
        var revBal = new Dictionary<string, decimal>();
        foreach (var c in Under("511", "515", "711")) revBal[c] = -B(c);
        if (rev is not null) revBal[rev] = revBal.GetValueOrDefault(rev) - deductions;
        foreach (var (c, amt) in revBal) Add($"Kết chuyển doanh thu, thu nhập {c}", c, ResultAccount, amt);

        // 3. Expenses → 911
        foreach (var c in Under("632", "635", "641", "642", "811", "821")) Add($"Kết chuyển chi phí {c}", ResultAccount, c, B(c));

        // 4. Profit / loss → 4212
        var profit = revBal.Values.Sum() - Under("632", "635", "641", "642", "811", "821").Sum(B);
        Add(profit >= 0 ? "Kết chuyển lãi" : "Kết chuyển lỗ", ResultAccount, RetainedEarnings, profit);
        return lines;
    }

    public async Task<Voucher> CloseAsync(int year, int month, CancellationToken ct = default)
    {
        var (_, to) = Period(year, month);
        if (await db.Vouchers.AnyAsync(v => v.Type == VoucherType.Closing && v.SourceType == "Closing" && v.PostingDate == to, ct))
            throw new DomainException($"Kỳ {month:D2}/{year} đã có chứng từ kết chuyển. Xóa chứng từ cũ trước khi kết chuyển lại.", "conflict");
        var lines = await PreviewAsync(year, month, ct);
        if (lines.Count == 0) throw new DomainException("Không có số liệu cần kết chuyển trong kỳ.");
        return await vouchers.CreateAsync(new VoucherInput(VoucherType.Closing, to, to,
            $"Kết chuyển xác định kết quả kinh doanh tháng {month:D2}/{year}", null, null, "VND", 1, lines, Post: true, SourceType: "Closing"), ct);
    }

    public static (DateOnly from, DateOnly to) Period(int year, int month)
    {
        var from = new DateOnly(year, month, 1);
        return (from, from.AddMonths(1).AddDays(-1));
    }
}
