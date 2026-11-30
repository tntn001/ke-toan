using KeToan.Api.Assets;
using KeToan.Api.Data;
using KeToan.Domain.Assets;
using KeToan.Domain.Common;
using KeToan.Domain.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace KeToan.Api.Controllers;

public record AssetInput(string Code, string Name, AssetKind Kind, decimal Cost, DateOnly StartDate, int Months, decimal OpeningAccumulated, int OpeningMonthsUsed,
    string AssetAccount, string? AccumulatedAccount, string ExpenseAccount, Guid? ProjectId, AssetStatus Status, DateOnly? DisposedDate, string? Note);
public record RunDepreciationInput(int Year, int Month, bool Post = false);

[ApiController]
[Route("api/assets")]
public class AssetsController(AppDbContext db, DepreciationService service) : ControllerBase
{
    [HttpGet]
    [Authorize(Policy = Permissions.ViewAccounting)]
    public async Task<IEnumerable<object>> List(CancellationToken ct)
    {
        var assets = await db.Assets.AsNoTracking().OrderBy(a => a.Kind).ThenBy(a => a.Code).ToListAsync(ct);
        var acc = await db.DepreciationEntries.GroupBy(d => d.AssetId).Select(g => new { g.Key, Sum = g.Sum(d => d.Amount), Last = g.Max(d => d.Year * 100 + d.Month) })
            .ToDictionaryAsync(x => x.Key, ct);
        return assets.Select(a =>
        {
            var done = acc.GetValueOrDefault(a.Id);
            var accumulated = a.OpeningAccumulated + (done?.Sum ?? 0);
            return new { asset = a, accumulated, remaining = a.Cost - accumulated, lastPeriod = done?.Last, monthly = a.Months > 0 ? Math.Round(a.Cost / a.Months, 0) : 0 };
        });
    }

    [HttpPost]
    [Authorize(Policy = Permissions.EditAccounting)]
    public async Task<Asset> Create(AssetInput i, CancellationToken ct)
    {
        var a = new Asset { Code = "", Name = "" };
        await ApplyAsync(a, i, ct);
        db.Assets.Add(a);
        await db.SaveChangesAsync(ct);
        return a;
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = Permissions.EditAccounting)]
    public async Task<Asset> Update(Guid id, AssetInput i, CancellationToken ct)
    {
        var a = await db.Assets.FindAsync([id], ct) ?? throw new DomainException("Không tìm thấy tài sản.", "not_found");
        var hasEntries = await db.DepreciationEntries.AnyAsync(d => d.AssetId == id, ct);
        if (hasEntries && (a.Cost != i.Cost || a.StartDate != i.StartDate || a.OpeningAccumulated != i.OpeningAccumulated || a.OpeningMonthsUsed != i.OpeningMonthsUsed))
            throw new DomainException("Tài sản đã trích khấu hao: không sửa nguyên giá, ngày bắt đầu, số đầu kỳ. Có thể sửa số tháng còn lại, tài khoản, trạng thái.");
        await ApplyAsync(a, i, ct);
        await db.SaveChangesAsync(ct);
        return a;
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = Permissions.EditAccounting)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var a = await db.Assets.FindAsync([id], ct) ?? throw new DomainException("Không tìm thấy tài sản.", "not_found");
        if (await db.DepreciationEntries.AnyAsync(d => d.AssetId == id, ct)) throw new DomainException("Tài sản đã trích khấu hao, chỉ có thể ghi giảm (thanh lý).");
        db.Assets.Remove(a);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpGet("depreciation/{year:int}/{month:int}")]
    [Authorize(Policy = Permissions.ViewAccounting)]
    public Task<List<DepreciationPreviewRow>> Preview(int year, int month, CancellationToken ct) => service.PreviewAsync(year, month, ct);

    [HttpPost("depreciation")]
    [Authorize(Policy = Permissions.EditAccounting)]
    public async Task<object> Run(RunDepreciationInput i, CancellationToken ct)
    {
        if (i.Post && !User.IsInRole(nameof(Role.Admin)) && !User.IsInRole(nameof(Role.ChiefAccountant)) && !User.IsInRole(nameof(Role.Accountant)))
            throw new DomainException("Bạn không có quyền ghi sổ.");
        var v = await service.RunAsync(i.Year, i.Month, i.Post, ct);
        return new { v.Id, v.Number };
    }

    private async Task ApplyAsync(Asset a, AssetInput i, CancellationToken ct)
    {
        var code = i.Code.Trim().ToUpperInvariant();
        if (code.Length == 0 || string.IsNullOrWhiteSpace(i.Name)) throw new DomainException("Cần nhập mã và tên tài sản.");
        if (await db.Assets.AnyAsync(x => x.Code == code && x.Id != a.Id, ct)) throw new DomainException($"Mã {code} đã tồn tại.", "duplicate");
        if (i.Cost <= 0) throw new DomainException("Nguyên giá phải lớn hơn 0.");
        if (i.Months <= 0 || i.Months > 600) throw new DomainException("Thời gian khấu hao/phân bổ không hợp lệ.");
        if (i.OpeningAccumulated < 0 || i.OpeningAccumulated > i.Cost) throw new DomainException("Số đã khấu hao đầu kỳ không hợp lệ.");
        if (i.OpeningMonthsUsed < 0 || i.OpeningMonthsUsed > i.Months) throw new DomainException("Số tháng đã khấu hao đầu kỳ không hợp lệ.");
        var accounts = i.Kind == AssetKind.FixedAsset ? new[] { i.AssetAccount, i.AccumulatedAccount ?? "", i.ExpenseAccount } : [i.AssetAccount, i.ExpenseAccount];
        foreach (var code2 in accounts)
        {
            var acc = await db.Accounts.FindAsync([code2], ct) ?? throw new DomainException($"TK {code2} không tồn tại.");
            if (acc.HasChildren || !acc.IsActive) throw new DomainException($"TK {code2} không hạch toán được (có TK con hoặc ngừng dùng).");
        }
        if (i.Kind == AssetKind.FixedAsset && !i.AssetAccount.StartsWith("21")) throw new DomainException("TSCĐ phải dùng TK 211 hoặc 213.");
        if (i.Kind == AssetKind.FixedAsset && !(i.AccumulatedAccount ?? "").StartsWith("214")) throw new DomainException("TSCĐ cần TK hao mòn 214x.");
        a.Code = code; a.Name = i.Name.Trim(); a.Kind = i.Kind; a.Cost = PostingRulesRound(i.Cost); a.StartDate = i.StartDate; a.Months = i.Months;
        a.OpeningAccumulated = PostingRulesRound(i.OpeningAccumulated); a.OpeningMonthsUsed = i.OpeningMonthsUsed; a.AssetAccount = i.AssetAccount;
        a.AccumulatedAccount = i.Kind == AssetKind.FixedAsset ? i.AccumulatedAccount : null; a.ExpenseAccount = i.ExpenseAccount; a.ProjectId = i.ProjectId;
        a.Status = i.Status; a.DisposedDate = i.Status == AssetStatus.Disposed ? i.DisposedDate ?? throw new DomainException("Cần ngày ghi giảm.") : null; a.Note = i.Note;
    }

    private static decimal PostingRulesRound(decimal v) => Domain.Accounting.PostingRules.RoundVnd(v);
}
