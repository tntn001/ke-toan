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
public class ReportsController(LedgerService ledger, AppDbContext db) : ControllerBase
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
