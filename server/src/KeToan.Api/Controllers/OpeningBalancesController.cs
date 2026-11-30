using KeToan.Api.Data;
using KeToan.Domain.Accounting;
using KeToan.Domain.Common;
using KeToan.Domain.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace KeToan.Api.Controllers;

public record OpeningBalanceInput(string AccountCode, Guid? PartnerId, Guid? ProjectId, decimal Debit, decimal Credit, decimal? DebitFc, decimal? CreditFc);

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
        }));
        await db.SaveChangesAsync(ct);
        return new { totalDebit = totalDr, totalCredit = totalCr, balanced = totalDr == totalCr };
    }
}
