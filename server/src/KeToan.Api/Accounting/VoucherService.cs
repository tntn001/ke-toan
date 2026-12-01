using KeToan.Api.Auth;
using KeToan.Api.Data;
using KeToan.Domain.Accounting;
using KeToan.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace KeToan.Api.Accounting;

public record VoucherLineInput(
    string Description, string DebitAccount, string CreditAccount, decimal Amount,
    decimal? AmountFc = null, Guid? DebitPartnerId = null, Guid? CreditPartnerId = null, Guid? ProjectId = null);

public record VoucherInput(
    VoucherType Type, DateOnly PostingDate, DateOnly? DocumentDate, string Description,
    Guid? PartnerId, string? PartnerName, string? Currency, decimal? ExchangeRate,
    List<VoucherLineInput> Lines, bool Post = false, string? SourceType = null, Guid? SourceId = null);

/// <summary>Tạo, sửa, ghi sổ, bỏ ghi sổ chứng từ. Mọi kiểm tra nghiệp vụ nằm ở <see cref="PostingRules"/>.</summary>
public class VoucherService(AppDbContext db, ICurrentUser user, TimeProvider clock)
{
    public async Task<Voucher> CreateAsync(VoucherInput input, CancellationToken ct = default)
    {
        var v = new Voucher
        {
            Type = input.Type,
            Number = "",
            Description = input.Description?.Trim() ?? "",
            CreatedBy = user.UserId,
            SourceType = input.SourceType,
            SourceId = input.SourceId,
        };
        Apply(v, input);
        await ValidateAsync(v, ct);     // drafts are validated too, so errors surface at entry time
        // Cấp số sau khi kiểm tra hợp lệ để chứng từ bị từ chối không làm nhảy số.
        v.Number = await NextNumberAsync(input.Type, input.PostingDate.Year, ct);
        db.Vouchers.Add(v);
        if (input.Post) MarkPosted(v);
        await db.SaveChangesAsync(ct);
        return v;
    }

    public async Task<Voucher> UpdateAsync(Guid id, VoucherInput input, CancellationToken ct = default)
    {
        var v = await LoadAsync(id, ct);
        if (v.Status == VoucherStatus.Posted)
            throw new DomainException("Chứng từ đã ghi sổ. Bỏ ghi sổ trước khi sửa.", "conflict");
        await EnsureOpenAsync(v.PostingDate, ct);
        db.VoucherLines.RemoveRange(v.Lines);
        v.Lines = [];
        Apply(v, input);
        await ValidateAsync(v, ct);
        db.VoucherLines.AddRange(v.Lines);
        if (input.Post) MarkPosted(v);
        await db.SaveChangesAsync(ct);
        return v;
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var v = await LoadAsync(id, ct);
        if (v.Status == VoucherStatus.Posted)
            throw new DomainException("Không xóa được chứng từ đã ghi sổ. Bỏ ghi sổ trước.", "conflict");
        await EnsureOpenAsync(v.PostingDate, ct);
        // Chứng từ sinh từ hóa đơn: trả hóa đơn về trạng thái chưa hạch toán.
        if (v.SourceType == "Invoice" && v.SourceId is { } sid && await db.Invoices.FindAsync([sid], ct) is { } inv)
        {
            inv.VoucherId = null;
            inv.Status = Domain.Invoices.InvoiceStatus.New;
        }
        if (v.SourceType == "Depreciation")
            db.DepreciationEntries.RemoveRange(db.DepreciationEntries.Where(d => d.VoucherId == v.Id));
        if (v.SourceType == "PayrollRun" && v.SourceId is { } rid && await db.PayrollRuns.FindAsync([rid], ct) is { } run)
        {
            run.VoucherId = null;
            run.Status = Domain.Payroll.PayrollStatus.Draft;
        }
        db.Vouchers.Remove(v);
        await db.SaveChangesAsync(ct);
    }

    public async Task<Voucher> PostAsync(Guid id, CancellationToken ct = default)
    {
        var v = await LoadAsync(id, ct);
        if (v.Status == VoucherStatus.Posted) return v;
        await ValidateAsync(v, ct);
        MarkPosted(v);
        await db.SaveChangesAsync(ct);
        return v;
    }

    public async Task<Voucher> UnpostAsync(Guid id, CancellationToken ct = default)
    {
        var v = await LoadAsync(id, ct);
        if (v.Status == VoucherStatus.Draft) return v;
        await EnsureOpenAsync(v.PostingDate, ct);
        v.Status = VoucherStatus.Draft;
        v.PostedAt = null;
        v.PostedBy = null;
        await db.SaveChangesAsync(ct);
        return v;
    }

    public async Task<Voucher> LoadAsync(Guid id, CancellationToken ct) =>
        await db.Vouchers.Include(x => x.Lines.OrderBy(l => l.LineNo)).FirstOrDefaultAsync(x => x.Id == id, ct)
        ?? throw new DomainException("Không tìm thấy chứng từ.", "not_found");

    private void MarkPosted(Voucher v)
    {
        v.Status = VoucherStatus.Posted;
        v.PostedAt = clock.GetUtcNow();
        v.PostedBy = user.UserId;
    }

    private static void Apply(Voucher v, VoucherInput input)
    {
        v.PostingDate = input.PostingDate;
        v.DocumentDate = input.DocumentDate ?? input.PostingDate;
        v.Description = input.Description?.Trim() ?? "";
        v.PartnerId = input.PartnerId;
        v.PartnerName = input.PartnerName?.Trim();
        v.Currency = string.IsNullOrWhiteSpace(input.Currency) ? "VND" : input.Currency.Trim().ToUpperInvariant();
        v.ExchangeRate = v.Currency == "VND" ? 1 : input.ExchangeRate ?? 0;
        var n = 0;
        v.Lines = input.Lines.Select(l => new VoucherLine
        {
            VoucherId = v.Id,
            LineNo = ++n,
            Description = string.IsNullOrWhiteSpace(l.Description) ? v.Description : l.Description.Trim(),
            DebitAccount = l.DebitAccount.Trim(),
            CreditAccount = l.CreditAccount.Trim(),
            // Foreign-currency vouchers: VND amount derives from original amount × rate when not given.
            Amount = l.Amount > 0 ? l.Amount : PostingRules.RoundVnd((l.AmountFc ?? 0) * v.ExchangeRate),
            AmountFc = v.Currency == "VND" ? null : l.AmountFc,
            DebitPartnerId = l.DebitPartnerId,
            CreditPartnerId = l.CreditPartnerId,
            ProjectId = l.ProjectId,
        }).ToList();
    }

    private async Task ValidateAsync(Voucher v, CancellationToken ct)
    {
        var codes = v.Lines.SelectMany(l => new[] { l.DebitAccount, l.CreditAccount }).Distinct().ToList();
        var accounts = await db.Accounts.Where(a => codes.Contains(a.Code)).ToDictionaryAsync(a => a.Code, ct);
        var locked = await LockedMonthsAsync(ct);
        PostingRules.Validate(v, accounts, d => locked.Contains((d.Year, d.Month)));
    }

    private async Task EnsureOpenAsync(DateOnly d, CancellationToken ct)
    {
        if (await db.FiscalPeriods.AnyAsync(p => p.Year == d.Year && p.Month == d.Month && p.Status == PeriodStatus.Locked, ct))
            throw new DomainException($"Kỳ {d:MM/yyyy} đã khóa sổ.", "period_locked");
    }

    private async Task<HashSet<(int, int)>> LockedMonthsAsync(CancellationToken ct) =>
        (await db.FiscalPeriods.Where(p => p.Status == PeriodStatus.Locked).Select(p => new { p.Year, p.Month }).ToListAsync(ct))
        .Select(p => (p.Year, p.Month)).ToHashSet();

    /// <summary>Cấp số chứng từ liên tục theo loại và năm: PC2026-00001. Atomic nhờ upsert ... RETURNING.</summary>
    public async Task<string> NextNumberAsync(VoucherType type, int year, CancellationToken ct)
    {
        var n = await db.Database.SqlQuery<int>($"""
            INSERT INTO voucher_sequences ("Type", "Year", "Next") VALUES ({type.ToString()}, {year}, 2)
            ON CONFLICT ("Type", "Year") DO UPDATE SET "Next" = voucher_sequences."Next" + 1
            RETURNING "Next" - 1 AS "Value"
            """).ToListAsync(ct);
        return $"{VoucherTypes.Prefix(type)}{year}-{n[0]:D5}";
    }
}
