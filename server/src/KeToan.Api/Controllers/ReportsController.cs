using KeToan.Api.Accounting;
using KeToan.Api.Data;
using KeToan.Api.Infrastructure;
using KeToan.Domain.Accounting;
using KeToan.Domain.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace KeToan.Api.Controllers;

[ApiController]
[Route("api/reports")]
[Authorize(Policy = Permissions.ViewAccounting)]
public class ReportsController(LedgerService ledger, AppDbContext db, FinancialStatementService fs) : ControllerBase
{
    private static string Range(DateOnly f, DateOnly t) => $"Từ ngày {f:dd/MM/yyyy} đến ngày {t:dd/MM/yyyy}";

    [HttpGet("trial-balance")]
    public async Task<IActionResult> TrialBalance([FromQuery] DateOnly from, [FromQuery] DateOnly to, [FromQuery] bool excel = false, CancellationToken ct = default)
    {
        var rows = await ledger.TrialBalanceAsync(from, to, ct);
        if (!excel) return Ok(rows);
        return ExcelExport.File($"BangCanDoiTaiKhoan_{from:yyyyMMdd}_{to:yyyyMMdd}.xlsx", "BẢNG CÂN ĐỐI TÀI KHOẢN", Range(from, to), rows,
            new ExcelColumn<TrialBalanceRow>("Số hiệu TK", r => r.Code, Width: 10),
            new("Tên tài khoản", r => r.Name, Width: 45),
            new("Dư Nợ đầu kỳ", r => r.OpeningDebit, true, 16), new("Dư Có đầu kỳ", r => r.OpeningCredit, true, 16),
            new("Phát sinh Nợ", r => r.PeriodDebit, true, 16), new("Phát sinh Có", r => r.PeriodCredit, true, 16),
            new("Dư Nợ cuối kỳ", r => r.ClosingDebit, true, 16), new("Dư Có cuối kỳ", r => r.ClosingCredit, true, 16));
    }

    [HttpGet("ledger")]
    public async Task<IActionResult> Ledger([FromQuery] string account, [FromQuery] DateOnly from, [FromQuery] DateOnly to,
        [FromQuery] Guid? partnerId, [FromQuery] Guid? projectId, [FromQuery] bool excel = false, CancellationToken ct = default)
    {
        var r = await ledger.LedgerAsync(account, from, to, partnerId, projectId, ct);
        if (!excel) return Ok(r);
        var rows = new List<LedgerRow> { new(from, from, Guid.Empty, "", "Số dư đầu kỳ", "", "", 0, 0, r.Opening, null, null, null) };
        rows.AddRange(r.Rows);
        return ExcelExport.File($"SoChiTiet_{account}_{from:yyyyMMdd}_{to:yyyyMMdd}.xlsx", $"SỔ CHI TIẾT TÀI KHOẢN {r.Account} - {r.AccountName}", Range(from, to), rows,
            new ExcelColumn<LedgerRow>("Ngày hạch toán", x => x.Number == "" ? null : x.PostingDate.ToString("dd/MM/yyyy"), Width: 12),
            new("Số chứng từ", x => x.Number, Width: 14), new("Diễn giải", x => x.Description, Width: 45),
            new("TK", x => x.Account, Width: 8), new("TK đối ứng", x => x.CounterAccount, Width: 10),
            new("Đối tượng", x => x.PartnerName, Width: 25),
            new("Phát sinh Nợ", x => x.Debit, true, 16), new("Phát sinh Có", x => x.Credit, true, 16), new("Số dư (Nợ − Có)", x => x.Balance, true, 16));
    }

    /// <summary>Tổng hợp công nợ theo đối tượng.</summary>
    [HttpGet("partner-summary")]
    public async Task<IActionResult> PartnerSummary([FromQuery] string account, [FromQuery] DateOnly from, [FromQuery] DateOnly to, [FromQuery] bool excel = false, CancellationToken ct = default)
    {
        var acc = await db.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Code == account, ct)
                  ?? throw new Domain.Common.DomainException("Tài khoản không tồn tại.", "not_found");
        var rows = await ledger.PartnerSummaryAsync(account, from, to, ct);
        if (!excel) return Ok(rows);
        return ExcelExport.File($"TongHopCongNo_{account}_{from:yyyyMMdd}_{to:yyyyMMdd}.xlsx", $"TỔNG HỢP CÔNG NỢ TÀI KHOẢN {acc.Code} - {acc.Name}", Range(from, to), rows,
            new ExcelColumn<PartnerBalanceRow>("Mã đối tượng", r => r.PartnerCode, Width: 14), new("Tên đối tượng", r => r.PartnerName, Width: 40),
            new("Mã số thuế", r => r.TaxCode, Width: 14),
            new("Dư Nợ đầu kỳ", r => r.OpeningDebit, true, 16), new("Dư Có đầu kỳ", r => r.OpeningCredit, true, 16),
            new("Phát sinh Nợ", r => r.PeriodDebit, true, 16), new("Phát sinh Có", r => r.PeriodCredit, true, 16),
            new("Dư Nợ cuối kỳ", r => r.ClosingDebit, true, 16), new("Dư Có cuối kỳ", r => r.ClosingCredit, true, 16));
    }

    /// <summary>Báo cáo kết quả hoạt động kinh doanh (so sánh cùng kỳ năm trước).</summary>
    [HttpGet("income-statement")]
    public async Task<IActionResult> IncomeStatement([FromQuery] DateOnly from, [FromQuery] DateOnly to, [FromQuery] bool excel = false, CancellationToken ct = default)
    {
        var rows = await fs.IncomeStatementAsync(from, to, ct);
        if (!excel) return Ok(rows);
        return ExcelExport.File($"KetQuaKinhDoanh_{from:yyyyMMdd}_{to:yyyyMMdd}.xlsx", "BÁO CÁO KẾT QUẢ HOẠT ĐỘNG KINH DOANH", Range(from, to), rows,
            new ExcelColumn<StatementRow>("Chỉ tiêu", r => r.Name, Width: 55), new("Mã số", r => r.Code, Width: 8),
            new("Kỳ này", r => r.Current, true, 18), new("Cùng kỳ năm trước", r => r.Previous, true, 18));
    }

    /// <summary>Báo cáo tình hình tài chính tại ngày (so sánh với 31/12 năm trước).</summary>
    [HttpGet("balance-sheet")]
    public async Task<IActionResult> BalanceSheet([FromQuery] DateOnly at, [FromQuery] bool excel = false, CancellationToken ct = default)
    {
        var rows = await fs.BalanceSheetAsync(at, ct);
        if (!excel) return Ok(rows);
        return ExcelExport.File($"TinhHinhTaiChinh_{at:yyyyMMdd}.xlsx", "BÁO CÁO TÌNH HÌNH TÀI CHÍNH", $"Tại ngày {at:dd/MM/yyyy}", rows,
            new ExcelColumn<StatementRow>("Chỉ tiêu", r => (r.Level > 1 ? "    " : "") + r.Name, Width: 55), new("Mã số", r => r.Code, Width: 8),
            new("Số cuối kỳ", r => r.Current, true, 18), new($"Số đầu năm (31/12/{at.Year - 1})", r => r.Previous, true, 18));
    }

    /// <summary>Số liệu cho trang tổng quan.</summary>
    [HttpGet("dashboard")]
    public async Task<object> Dashboard([FromQuery] DateOnly? at, CancellationToken ct = default)
    {
        var d = at ?? DateOnly.FromDateTime(DateTime.Today);
        var bal = await ledger.NetBalancesAsync(d, ct: ct);
        decimal Net(string p) => bal.Where(kv => kv.Key.StartsWith(p)).Sum(kv => kv.Value);
        var monthStart = new DateOnly(d.Year, d.Month, 1);
        var yearStart = new DateOnly(d.Year, 1, 1);
        async Task<(decimal rev, decimal exp)> Pl(DateOnly from)
        {
            var rows = await fs.IncomeStatementAsync(from, d, ct);
            decimal V(string code) => rows.First(r => r.Code == code).Current;
            return (V("10") + V("21") + V("31"), V("11") + V("22") + V("25") + V("26") + V("32") + V("51") + V("52"));
        }
        var m = await Pl(monthStart);
        var y = await Pl(yearStart);
        var months = new List<object>();
        for (var i = 5; i >= 0; i--)
        {
            var s = monthStart.AddMonths(-i);
            var rows = await fs.IncomeStatementAsync(s, s.AddMonths(1).AddDays(-1), ct);
            decimal V(string code) => rows.First(r => r.Code == code).Current;
            months.Add(new { month = $"{s.Month:D2}/{s.Year}", revenue = V("10") + V("21") + V("31"), profit = V("50") });
        }
        var drafts = await db.Vouchers.CountAsync(v => v.Status == VoucherStatus.Draft, ct);
        var newInvoices = await db.Invoices.CountAsync(i => i.Status == Domain.Invoices.InvoiceStatus.New, ct);
        return new
        {
            at = d, cash = Net("111"), bank = Net("112"),
            receivable = (await ledger.PartnerSummaryAsync("131", yearStart, d, ct)).Sum(r => r.ClosingDebit),
            payable = (await ledger.PartnerSummaryAsync("331", yearStart, d, ct)).Sum(r => r.ClosingCredit),
            monthRevenue = m.rev, monthExpense = m.exp, yearRevenue = y.rev, yearExpense = y.exp, months, drafts, newInvoices,
        };
    }

    /// <summary>Sổ Nhật ký chung.</summary>
    [HttpGet("journal")]
    public async Task<IActionResult> Journal([FromQuery] DateOnly from, [FromQuery] DateOnly to, [FromQuery] bool excel = false, CancellationToken ct = default)
    {
        var rows = await db.VoucherLines.Join(db.Vouchers, l => l.VoucherId, v => v.Id, (l, v) => new { l, v })
            .Where(x => x.v.Status == VoucherStatus.Posted && x.v.PostingDate >= from && x.v.PostingDate <= to)
            .OrderBy(x => x.v.PostingDate).ThenBy(x => x.v.Number).ThenBy(x => x.l.LineNo)
            .Select(x => new JournalRow(x.v.PostingDate, x.v.Number, x.v.DocumentDate, x.l.Description, x.l.DebitAccount, x.l.CreditAccount, x.l.Amount, x.v.Id))
            .ToListAsync(ct);
        if (!excel) return Ok(rows);
        return ExcelExport.File($"NhatKyChung_{from:yyyyMMdd}_{to:yyyyMMdd}.xlsx", "SỔ NHẬT KÝ CHUNG", Range(from, to), rows,
            new ExcelColumn<JournalRow>("Ngày hạch toán", x => x.PostingDate.ToString("dd/MM/yyyy"), Width: 12),
            new("Số chứng từ", x => x.Number, Width: 14), new("Ngày chứng từ", x => x.DocumentDate.ToString("dd/MM/yyyy"), Width: 12),
            new("Diễn giải", x => x.Description, Width: 45), new("TK Nợ", x => x.DebitAccount, Width: 8), new("TK Có", x => x.CreditAccount, Width: 8),
            new("Số tiền", x => x.Amount, true, 16));
    }
}

public record JournalRow(DateOnly PostingDate, string Number, DateOnly DocumentDate, string Description, string DebitAccount, string CreditAccount, decimal Amount, Guid VoucherId);
