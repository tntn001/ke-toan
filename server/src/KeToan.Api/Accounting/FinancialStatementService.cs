using KeToan.Api.Data;
using KeToan.Domain.Accounting;
using Microsoft.EntityFrameworkCore;

namespace KeToan.Api.Accounting;

public record StatementRow(string Code, string Name, decimal Current, decimal Previous, int Level = 1, bool Bold = false, string? Note = null);

/// <summary>
/// Báo cáo tài chính rút gọn: Báo cáo kết quả hoạt động kinh doanh và Báo cáo tình hình tài chính.
/// Cách lấy số theo nhóm tài khoản TT99; mã số chỉ tiêu theo cấu trúc mẫu B01/B02 quen thuộc, cần đối chiếu mẫu biểu Phụ lục TT99 trước khi nộp.
/// </summary>
public class FinancialStatementService(AppDbContext db, LedgerService ledger)
{
    /// <summary>Phát sinh (Có − Nợ hoặc Nợ − Có) theo tiền tố TK trong khoảng, không tính chứng từ kết chuyển.</summary>
    private async Task<Func<string, bool, decimal>> TurnoverAsync(DateOnly from, DateOnly to, CancellationToken ct)
    {
        var m = await ledger.Movements(to, excludeClosing: true).Where(x => x.Date >= from)
            .GroupBy(x => x.Account).Select(g => new { g.Key, Dr = g.Sum(x => x.Debit), Cr = g.Sum(x => x.Credit) }).ToListAsync(ct);
        return (prefix, credit) => m.Where(x => x.Key.StartsWith(prefix)).Sum(x => credit ? x.Cr - x.Dr : x.Dr - x.Cr);
    }

    public async Task<List<StatementRow>> IncomeStatementAsync(DateOnly from, DateOnly to, CancellationToken ct)
    {
        var len = to.DayNumber - from.DayNumber;
        var pFrom = from.AddYears(-1); var pTo = to.AddYears(-1);
        var cur = await TurnoverAsync(from, to, ct);
        var prev = await TurnoverAsync(pFrom, pTo, ct);
        List<StatementRow> Build(Func<string, bool, decimal> t)
        {
            var r01 = t("511", true); var r02 = t("521", false); var r10 = r01 - r02;
            var r11 = t("632", false); var r20 = r10 - r11;
            var r21 = t("515", true); var r22 = t("635", false);
            var r25 = t("641", false); var r26 = t("642", false);
            var r30 = r20 + r21 - r22 - r25 - r26;
            var r31 = t("711", true); var r32 = t("811", false); var r40 = r31 - r32;
            var r50 = r30 + r40; var r51 = t("8211", false); var r52 = t("8212", false); var r60 = r50 - r51 - r52;
            return
            [
                new("01", "Doanh thu bán hàng và cung cấp dịch vụ", r01, 0), new("02", "Các khoản giảm trừ doanh thu", r02, 0),
                new("10", "Doanh thu thuần về bán hàng và cung cấp dịch vụ", r10, 0, Bold: true), new("11", "Giá vốn hàng bán", r11, 0),
                new("20", "Lợi nhuận gộp về bán hàng và cung cấp dịch vụ", r20, 0, Bold: true), new("21", "Doanh thu hoạt động tài chính", r21, 0),
                new("22", "Chi phí tài chính", r22, 0), new("25", "Chi phí bán hàng", r25, 0), new("26", "Chi phí quản lý doanh nghiệp", r26, 0),
                new("30", "Lợi nhuận thuần từ hoạt động kinh doanh", r30, 0, Bold: true), new("31", "Thu nhập khác", r31, 0), new("32", "Chi phí khác", r32, 0),
                new("40", "Lợi nhuận khác", r40, 0, Bold: true), new("50", "Tổng lợi nhuận kế toán trước thuế", r50, 0, Bold: true),
                new("51", "Chi phí thuế TNDN hiện hành", r51, 0), new("52", "Chi phí thuế TNDN hoãn lại", r52, 0),
                new("60", "Lợi nhuận sau thuế thu nhập doanh nghiệp", r60, 0, Bold: true),
            ];
        }
        var c = Build(cur); var p = Build(prev);
        return c.Select((r, i) => r with { Previous = p[i].Current }).ToList();
    }

    /// <summary>Số dư từng TK lá theo đối tượng tại ngày (gồm số dư đầu kỳ), để trình bày công nợ hai bên.</summary>
    private async Task<Func<string, int, decimal>> BalancesAsync(DateOnly at, CancellationToken ct)
    {
        var moves = await ledger.Movements(at).GroupBy(m => new { m.Account, m.PartnerId })
            .Select(g => new { g.Key.Account, g.Key.PartnerId, Net = g.Sum(m => m.Debit - m.Credit) }).ToListAsync(ct);
        var ob = await db.OpeningBalances.GroupBy(o => new { o.AccountCode, o.PartnerId })
            .Select(g => new { Account = g.Key.AccountCode, g.Key.PartnerId, Net = g.Sum(o => o.Debit - o.Credit) }).ToListAsync(ct);
        var cells = moves.Select(x => (x.Account, x.PartnerId, x.Net)).Concat(ob.Select(x => (x.Account, x.PartnerId, x.Net)))
            .GroupBy(x => (x.Account, x.PartnerId)).Select(g => (g.Key.Account, Net: g.Sum(x => x.Net))).ToList();
        // side: 0 = net (Nợ − Có), 1 = tổng dư Nợ theo đối tượng, -1 = tổng dư Có theo đối tượng
        return (prefix, side) => cells.Where(c => c.Account.StartsWith(prefix))
            .Sum(c => side == 0 ? c.Net : side > 0 ? Math.Max(c.Net, 0) : Math.Max(-c.Net, 0));
    }

    public async Task<List<StatementRow>> BalanceSheetAsync(DateOnly at, CancellationToken ct)
    {
        var cur = await BalancesAsync(at, ct);
        var prevDate = new DateOnly(at.Year - 1, 12, 31);
        var prev = await BalancesAsync(prevDate, ct);
        List<StatementRow> Build(Func<string, int, decimal> b)
        {
            decimal Dr(params string[] p) => p.Sum(x => b(x, 1));
            decimal Cr(params string[] p) => p.Sum(x => b(x, -1));
            decimal Net(params string[] p) => p.Sum(x => b(x, 0));
            var cash = Net("111", "112", "113");
            var invest = Net("121", "128") + Net("229");
            var recv = Dr("131");
            var prepaidSup = Dr("331");
            var otherRecv = Net("136") + Net("138") + Net("141") + Net("244") + Dr("3388");
            var inventory = Net("151", "152", "153", "154", "155", "156", "157", "158");
            var vat = Net("133");
            var taxRecv = Dr("333");
            var current = cash + invest + recv + prepaidSup + otherRecv + inventory + vat + taxRecv;
            var fa = Net("211") + Net("2141");
            var ifa = Net("213") + Net("2143");
            var prepaid = Net("242");
            var otherLong = Net("212") + Net("2142") + Net("217") + Net("2147") + Net("221", "222", "228") + Net("241") + Net("243");
            var nonCurrent = fa + ifa + prepaid + otherLong;
            var totalAssets = current + nonCurrent;

            var pay = Cr("331");
            var advCust = Cr("131");
            var tax = Cr("333");
            var wages = -Net("334");
            var otherPay = -Net("335") - Net("336") - Net("3381", "3382", "3383", "3384", "3386", "3387") + Cr("3388") - Net("344") - Net("352") - Net("353") - Net("357");
            var loans = -Net("341");
            var liabilities = pay + advCust + tax + wages + otherPay + loans;
            var capital = -Net("411");
            var retained = -Net("421");
            var otherEquity = -Net("412", "413", "414", "418", "419", "441") ;
            // TK loại 5–9 chưa kết chuyển trong kỳ: đưa vào lợi nhuận chưa phân phối để bảng cân đối.
            var unclosed = -(Net("5") + Net("6") + Net("7") + Net("8") + Net("9"));
            var equity = capital + retained + otherEquity + unclosed;
            return
            [
                new("100", "A. TÀI SẢN NGẮN HẠN", current, 0, Bold: true),
                new("110", "Tiền và các khoản tương đương tiền", cash, 0, 2), new("120", "Đầu tư tài chính ngắn hạn", invest, 0, 2),
                new("131", "Phải thu ngắn hạn của khách hàng", recv, 0, 2), new("132", "Trả trước cho người bán", prepaidSup, 0, 2),
                new("136", "Phải thu khác (tạm ứng, phải thu khác...)", otherRecv, 0, 2), new("140", "Hàng tồn kho (gồm chi phí dở dang)", inventory, 0, 2),
                new("152", "Thuế GTGT được khấu trừ", vat, 0, 2), new("153", "Thuế và các khoản khác phải thu Nhà nước", taxRecv, 0, 2),
                new("200", "B. TÀI SẢN DÀI HẠN", nonCurrent, 0, Bold: true),
                new("221", "Tài sản cố định hữu hình (giá trị còn lại)", fa, 0, 2), new("227", "Tài sản cố định vô hình (giá trị còn lại)", ifa, 0, 2),
                new("261", "Chi phí chờ phân bổ dài hạn (TK 242)", prepaid, 0, 2), new("268", "Tài sản dài hạn khác", otherLong, 0, 2),
                new("270", "TỔNG CỘNG TÀI SẢN", totalAssets, 0, Bold: true),
                new("300", "C. NỢ PHẢI TRẢ", liabilities, 0, Bold: true),
                new("311", "Phải trả người bán", pay, 0, 2), new("312", "Người mua trả tiền trước", advCust, 0, 2),
                new("313", "Thuế và các khoản phải nộp Nhà nước", tax, 0, 2), new("314", "Phải trả người lao động", wages, 0, 2),
                new("319", "Phải trả khác (BHXH, KPCĐ, phải trả khác...)", otherPay, 0, 2), new("320", "Vay và nợ thuê tài chính", loans, 0, 2),
                new("400", "D. VỐN CHỦ SỞ HỮU", equity, 0, Bold: true),
                new("411", "Vốn góp của chủ sở hữu", capital, 0, 2), new("420", "Vốn và quỹ khác", otherEquity, 0, 2),
                new("421", "Lợi nhuận sau thuế chưa phân phối", retained + unclosed, 0, 2, Note: unclosed != 0 ? "Gồm kết quả các TK loại 5–9 chưa kết chuyển" : null),
                new("440", "TỔNG CỘNG NGUỒN VỐN", liabilities + equity, 0, Bold: true),
            ];
        }
        var c = Build(cur); var p = Build(prev);
        return c.Select((r, i) => r with { Previous = p[i].Current }).ToList();
    }
}
