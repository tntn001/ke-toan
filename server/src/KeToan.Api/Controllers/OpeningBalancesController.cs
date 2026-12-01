using ClosedXML.Excel;
using KeToan.Api.Data;
using KeToan.Api.Infrastructure;
using KeToan.Domain.Accounting;
using KeToan.Domain.Common;
using KeToan.Domain.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace KeToan.Api.Controllers;

public record OpeningBalanceInput(string AccountCode, Guid? PartnerId, Guid? ProjectId, decimal Debit, decimal Credit, decimal? DebitFc = null, decimal? CreditFc = null, string? Currency = null);

/// <summary>Số dư đầu kỳ tại ngày bắt đầu sử dụng phần mềm. Chỉ sửa được khi kỳ đầu tiên chưa khóa.</summary>
[ApiController]
[Route("api/opening-balances")]
public class OpeningBalancesController(AppDbContext db) : ControllerBase
{
    [HttpGet]
    [Authorize(Policy = Permissions.ViewAccounting)]
    public async Task<object> List(CancellationToken ct)
    {
        var rows = await db.OpeningBalances.AsNoTracking().OrderBy(o => o.AccountCode).ToListAsync(ct);
        return new { items = rows, totalDebit = rows.Sum(r => r.Debit), totalCredit = rows.Sum(r => r.Credit) };
    }

    /// <summary>Thay toàn bộ số dư đầu kỳ (dùng cho màn hình nhập và import Excel).</summary>
    [HttpPut]
    [Authorize(Policy = Permissions.EditAccounting)]
    public async Task<object> Replace(List<OpeningBalanceInput> input, CancellationToken ct)
    {
        var settings = await db.CompanySettings.FirstAsync(ct);
        if (await db.FiscalPeriods.AnyAsync(p => p.Status == PeriodStatus.Locked && (p.Year > settings.StartDate.Year || (p.Year == settings.StartDate.Year && p.Month >= settings.StartDate.Month)), ct))
            throw new DomainException("Đã khóa sổ kỳ đầu tiên, không sửa được số dư đầu kỳ.", "period_locked");
        var accounts = await db.Accounts.ToDictionaryAsync(a => a.Code, ct);
        foreach (var (i, idx) in input.Select((x, n) => (x, n + 1)))
        {
            if (!accounts.TryGetValue(i.AccountCode, out var a)) throw new DomainException($"Dòng {idx}: TK {i.AccountCode} không tồn tại.");
            if (a.HasChildren) throw new DomainException($"Dòng {idx}: TK {a.Code} có tài khoản chi tiết, nhập vào tài khoản chi tiết.");
            if (a.TrackPartner && i.PartnerId is null) throw new DomainException($"Dòng {idx}: TK {a.Code} cần chi tiết theo đối tượng.");
            if (i.Debit < 0 || i.Credit < 0) throw new DomainException($"Dòng {idx}: số dư không được âm.");
            if (a.Class is >= 5 and <= 9) throw new DomainException($"Dòng {idx}: TK loại {a.Class} không có số dư đầu kỳ.");
        }
        var totalDr = input.Sum(i => i.Debit);
        var totalCr = input.Sum(i => i.Credit);
        db.OpeningBalances.RemoveRange(db.OpeningBalances);
        db.OpeningBalances.AddRange(input.Where(i => i.Debit != 0 || i.Credit != 0).Select(i => new OpeningBalance
        {
            AccountCode = i.AccountCode, PartnerId = i.PartnerId, ProjectId = i.ProjectId,
            Debit = i.Debit, Credit = i.Credit, DebitFc = i.DebitFc, CreditFc = i.CreditFc,
            Currency = (i.DebitFc ?? 0) != 0 || (i.CreditFc ?? 0) != 0 ? (string.IsNullOrWhiteSpace(i.Currency) ? "USD" : i.Currency.Trim().ToUpperInvariant()) : null,
        }));
        await db.SaveChangesAsync(ct);
        return new { totalDebit = totalDr, totalCredit = totalCr, balanced = totalDr == totalCr };
    }

    private static readonly string[] Cols = ["Số hiệu TK", "Mã đối tượng", "Mã dự án", "Dư Nợ", "Dư Có"];

    /// <summary>File mẫu nhập số dư đầu kỳ.</summary>
    [HttpGet("template")]
    [Authorize(Policy = Permissions.ViewAccounting)]
    public IActionResult Template()
    {
        using var wb = new XLWorkbook();
        var ws = wb.AddWorksheet("SoDuDauKy");
        for (var i = 0; i < Cols.Length; i++) { ws.Cell(1, i + 1).Value = Cols[i]; ws.Cell(1, i + 1).Style.Font.Bold = true; }
        ws.Cell(2, 1).Value = "1121"; ws.Cell(2, 4).Value = 150000000;
        ws.Cell(3, 1).Value = "131"; ws.Cell(3, 2).Value = "KH01"; ws.Cell(3, 4).Value = 20000000;
        ws.Cell(4, 1).Value = "4111"; ws.Cell(4, 5).Value = 170000000;
        ws.Column(1).Width = 12; ws.Column(2).Width = 16; ws.Column(3).Width = 14; ws.Columns(4, 5).Width = 18;
        ws.Range("D2:E1000").Style.NumberFormat.Format = "#,##0";
        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return File(ms.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "MauSoDuDauKy.xlsx");
    }

    /// <summary>Đọc file Excel số dư đầu kỳ, trả về các dòng đã đối chiếu mã (chưa lưu). Lỗi theo từng dòng.</summary>
    [HttpPost("parse-excel")]
    [Authorize(Policy = Permissions.EditAccounting)]
    public async Task<object> ParseExcel(IFormFile file, CancellationToken ct)
    {
        await using var stream = file.OpenReadStream();
        return await ParseAsync(ExcelImport.Read(stream, Required), ct);
    }

    /// <summary>Đọc số dư đầu kỳ từ Google Sheets (cùng cột với file mẫu Excel).</summary>
    [HttpPost("parse-sheet")]
    [Authorize(Policy = Permissions.EditAccounting)]
    public async Task<object> ParseSheet(SheetRef input, [FromServices] IGoogleSheets sheets, CancellationToken ct) =>
        await ParseAsync(ExcelImport.FromGrid(await sheets.ReadAsync(input.Spreadsheet, input.Range ?? "", ct), Required), ct);

    private static readonly string[] Required = ["Số hiệu TK", "Dư Nợ", "Dư Có"];

    private async Task<object> ParseAsync(ExcelImport.Sheet sheet, CancellationToken ct)
    {
        var accounts = await db.Accounts.AsNoTracking().ToDictionaryAsync(a => a.Code, ct);
        var partners = await db.Partners.AsNoTracking().ToDictionaryAsync(p => p.Code, p => p.Id, ct);
        var projects = await db.Projects.AsNoTracking().ToDictionaryAsync(p => p.Code, p => p.Id, ct);
        var rows = new List<object>();
        var errors = new List<string>();
        foreach (var (no, c) in sheet.Rows)
        {
            try
            {
                var code = c.Get("Số hiệu TK");
                if (!accounts.TryGetValue(code, out var a)) throw new DomainException($"Dòng {no}: TK \"{code}\" không tồn tại.");
                if (a.HasChildren) throw new DomainException($"Dòng {no}: TK {code} có TK chi tiết, nhập vào TK chi tiết.");
                var pc = c.Get("Mã đối tượng").ToUpperInvariant();
                Guid? pid = null;
                if (pc.Length > 0) pid = partners.TryGetValue(pc, out var x) ? x : throw new DomainException($"Dòng {no}: mã đối tượng {pc} chưa có trong danh mục.");
                if (a.TrackPartner && pid is null) throw new DomainException($"Dòng {no}: TK {code} cần mã đối tượng.");
                var jc = c.Get("Mã dự án");
                Guid? jid = null;
                if (jc.Length > 0) jid = projects.TryGetValue(jc, out var y) ? y : throw new DomainException($"Dòng {no}: mã dự án {jc} chưa có trong danh mục.");
                var dr = ExcelImport.Money(c.Get("Dư Nợ"), no, "Dư Nợ");
                var cr = ExcelImport.Money(c.Get("Dư Có"), no, "Dư Có");
                if (dr < 0 || cr < 0) throw new DomainException($"Dòng {no}: số dư không được âm.");
                rows.Add(new { accountCode = code, partnerId = pid, projectId = jid, debit = dr, credit = cr });
            }
            catch (DomainException e) { errors.Add(e.Message); }
        }
        return new { rows, errors };
    }
}
