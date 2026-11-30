using KeToan.Api.Data;
using KeToan.Domain.Accounting;
using Microsoft.EntityFrameworkCore;

namespace KeToan.Api.Accounting;

public record TrialBalanceRow(
    string Code, string Name, int Level, bool IsLeaf,
    decimal OpeningDebit, decimal OpeningCredit, decimal PeriodDebit, decimal PeriodCredit,
    decimal ClosingDebit, decimal ClosingCredit);

public record LedgerRow(
    DateOnly PostingDate, DateOnly DocumentDate, Guid VoucherId, string Number, string Description,
    string Account, string CounterAccount, decimal Debit, decimal Credit, decimal Balance,
    Guid? PartnerId, string? PartnerName, Guid? ProjectId);

public record PartnerBalanceRow(
    Guid? PartnerId, string PartnerCode, string PartnerName, string? TaxCode,
    decimal OpeningDebit, decimal OpeningCredit, decimal PeriodDebit, decimal PeriodCredit, decimal ClosingDebit, decimal ClosingCredit);

public record LedgerResult(string Account, string AccountName, decimal Opening, List<LedgerRow> Rows, decimal TotalDebit, decimal TotalCredit, decimal Closing);

/// <summary>Movement of one account on one side of a line (posted vouchers only).</summary>
public class Movement
{
    public string Account { get; init; } = "";
    public Guid? PartnerId { get; init; }
    public Guid? ProjectId { get; init; }
    public DateOnly Date { get; init; }
    public decimal Debit { get; init; }
    public decimal Credit { get; init; }
}

/// <summary>Sổ sách và báo cáo tổng hợp: bảng cân đối tài khoản, sổ chi tiết tài khoản, số dư.</summary>
public class LedgerService(AppDbContext db)
{
    /// <summary>All posted movements up to <paramref name="to"/>, both sides flattened. Optional voucher filter (e.g. exclude closing).</summary>
    public IQueryable<Movement> Movements(DateOnly to, bool excludeClosing = false)
    {
        var lines = db.VoucherLines.Join(db.Vouchers, l => l.VoucherId, v => v.Id, (l, v) => new { l, v })
            .Where(x => x.v.Status == VoucherStatus.Posted && x.v.PostingDate <= to);
        if (excludeClosing) lines = lines.Where(x => x.v.Type != VoucherType.Closing);
        var dr = lines.Select(x => new Movement { Account = x.l.DebitAccount, PartnerId = x.l.DebitPartnerId, ProjectId = x.l.ProjectId, Date = x.v.PostingDate, Debit = x.l.Amount, Credit = 0m });
        var cr = lines.Select(x => new Movement { Account = x.l.CreditAccount, PartnerId = x.l.CreditPartnerId, ProjectId = x.l.ProjectId, Date = x.v.PostingDate, Debit = 0m, Credit = x.l.Amount });
        return dr.Concat(cr);
    }

    public async Task<List<TrialBalanceRow>> TrialBalanceAsync(DateOnly from, DateOnly to, CancellationToken ct = default)
    {
        var accounts = await db.Accounts.AsNoTracking().ToDictionaryAsync(a => a.Code, ct);

        // Per leaf account + partner: opening net (OB + before from), period debit, period credit.
        var moves = await Movements(to)
            .GroupBy(m => new { m.Account, m.PartnerId })
            .Select(g => new
            {
                g.Key.Account, g.Key.PartnerId,
                Before = g.Where(m => m.Date < from).Sum(m => m.Debit - m.Credit),
                Dr = g.Where(m => m.Date >= from).Sum(m => m.Debit),
                Cr = g.Where(m => m.Date >= from).Sum(m => m.Credit),
            }).ToListAsync(ct);
        var ob = await db.OpeningBalances.AsNoTracking()
            .GroupBy(o => new { o.AccountCode, o.PartnerId })
            .Select(g => new { Account = g.Key.AccountCode, g.Key.PartnerId, Net = g.Sum(o => o.Debit - o.Credit) })
            .ToListAsync(ct);

        var cells = new Dictionary<(string, Guid?), (decimal open, decimal dr, decimal cr)>();
        foreach (var m in moves)
        {
            var k = (m.Account, m.PartnerId);
            var c = cells.GetValueOrDefault(k);
            cells[k] = (c.open + m.Before, c.dr + m.Dr, c.cr + m.Cr);
        }
        foreach (var o in ob)
        {
            var k = (o.Account, o.PartnerId);
            var c = cells.GetValueOrDefault(k);
            cells[k] = (c.open + o.Net, c.dr, c.cr);
        }

        // Present leaf balances (two-sided per partner for partner-tracked accounts), then roll up to ancestors.
        var totals = new Dictionary<string, (Side open, decimal dr, decimal cr, Side close)>();
        foreach (var grp in cells.GroupBy(c => c.Key.Item1))
        {
            if (!accounts.TryGetValue(grp.Key, out var acc)) continue;
            var open = Balances.Present(grp.Select(c => c.Value.open), acc.TrackPartner);
            var close = Balances.Present(grp.Select(c => c.Value.open + c.Value.dr - c.Value.cr), acc.TrackPartner);
            var dr = grp.Sum(c => c.Value.dr);
            var cr = grp.Sum(c => c.Value.cr);
            for (string? code = acc.Code; code is not null; code = accounts.GetValueOrDefault(code)?.ParentCode)
            {
                var t = totals.GetValueOrDefault(code);
                totals[code] = (t.open + open, t.dr + dr, t.cr + cr, t.close + close);
            }
        }

        return totals
            .Where(t => t.Value.open.Debit != 0 || t.Value.open.Credit != 0 || t.Value.dr != 0 || t.Value.cr != 0 || t.Value.close.Debit != 0 || t.Value.close.Credit != 0)
            .Select(t =>
            {
                var a = accounts[t.Key];
                return new TrialBalanceRow(a.Code, a.Name, a.Level, !a.HasChildren,
                    t.Value.open.Debit, t.Value.open.Credit, t.Value.dr, t.Value.cr, t.Value.close.Debit, t.Value.close.Credit);
            })
            .OrderBy(r => r.Code, StringComparer.Ordinal).ToList();
    }

    /// <summary>Sổ chi tiết tài khoản (gồm các tài khoản con), có thể lọc theo đối tượng, dự án.</summary>
    public async Task<LedgerResult> LedgerAsync(string account, DateOnly from, DateOnly to, Guid? partnerId, Guid? projectId, CancellationToken ct = default)
    {
        var acc = await db.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Code == account, ct)
                  ?? throw new Domain.Common.DomainException("Tài khoản không tồn tại.", "not_found");
        var prefix = account;

        var openingQ = Movements(from.AddDays(-1)).Where(m => m.Account.StartsWith(prefix));
        if (partnerId is not null) openingQ = openingQ.Where(m => m.PartnerId == partnerId);
        if (projectId is not null) openingQ = openingQ.Where(m => m.ProjectId == projectId);
        var opening = await openingQ.SumAsync(m => m.Debit - m.Credit, ct);
        var obQ = db.OpeningBalances.Where(o => o.AccountCode.StartsWith(prefix));
        if (partnerId is not null) obQ = obQ.Where(o => o.PartnerId == partnerId);
        if (projectId is not null) obQ = obQ.Where(o => o.ProjectId == projectId);
        opening += await obQ.SumAsync(o => o.Debit - o.Credit, ct);

        var q = db.VoucherLines.Join(db.Vouchers, l => l.VoucherId, v => v.Id, (l, v) => new { l, v })
            .Where(x => x.v.Status == VoucherStatus.Posted && x.v.PostingDate >= from && x.v.PostingDate <= to
                        && (x.l.DebitAccount.StartsWith(prefix) || x.l.CreditAccount.StartsWith(prefix)));
        if (projectId is not null) q = q.Where(x => x.l.ProjectId == projectId);
        var raw = await q.OrderBy(x => x.v.PostingDate).ThenBy(x => x.v.Number).ThenBy(x => x.l.LineNo)
            .Select(x => new { x.v.PostingDate, x.v.DocumentDate, VoucherId = x.v.Id, x.v.Number, x.l.Description,
                x.l.DebitAccount, x.l.CreditAccount, x.l.Amount, x.l.DebitPartnerId, x.l.CreditPartnerId, x.l.ProjectId })
            .ToListAsync(ct);

        var partnerNames = await db.Partners.AsNoTracking().ToDictionaryAsync(p => p.Id, p => p.Name, ct);
        var rows = new List<LedgerRow>();
        var bal = opening;
        foreach (var r in raw)
        {
            // A line can touch the account on both sides (e.g. 1121 -> 1122 under 112): emit both.
            if (r.DebitAccount.StartsWith(prefix) && (partnerId is null || r.DebitPartnerId == partnerId))
            {
                bal += r.Amount;
                rows.Add(new(r.PostingDate, r.DocumentDate, r.VoucherId, r.Number, r.Description, r.DebitAccount, r.CreditAccount,
                    r.Amount, 0, bal, r.DebitPartnerId, r.DebitPartnerId is { } p1 ? partnerNames.GetValueOrDefault(p1) : null, r.ProjectId));
            }
            if (r.CreditAccount.StartsWith(prefix) && (partnerId is null || r.CreditPartnerId == partnerId))
            {
                bal -= r.Amount;
                rows.Add(new(r.PostingDate, r.DocumentDate, r.VoucherId, r.Number, r.Description, r.CreditAccount, r.DebitAccount,
                    0, r.Amount, bal, r.CreditPartnerId, r.CreditPartnerId is { } p2 ? partnerNames.GetValueOrDefault(p2) : null, r.ProjectId));
            }
        }
        return new LedgerResult(acc.Code, acc.Name, opening, rows, rows.Sum(r => r.Debit), rows.Sum(r => r.Credit), bal);
    }

    /// <summary>Số dư (net Nợ − Có) của các tài khoản lá tại ngày, gồm số dư đầu kỳ. Dùng cho kết chuyển, BCTC.</summary>
    public async Task<Dictionary<string, decimal>> NetBalancesAsync(DateOnly asOf, DateOnly? from = null, bool excludeClosing = false, CancellationToken ct = default)
    {
        var q = Movements(asOf, excludeClosing);
        if (from is { } f) q = q.Where(m => m.Date >= f);
        var res = await q.GroupBy(m => m.Account).Select(g => new { g.Key, Net = g.Sum(m => m.Debit - m.Credit) })
            .ToDictionaryAsync(x => x.Key, x => x.Net, ct);
        if (from is null)
        {
            foreach (var o in await db.OpeningBalances.GroupBy(o => o.AccountCode).Select(g => new { g.Key, Net = g.Sum(o => o.Debit - o.Credit) }).ToListAsync(ct))
                res[o.Key] = res.GetValueOrDefault(o.Key) + o.Net;
        }
        return res;
    }

    /// <summary>Tổng hợp công nợ theo đối tượng của một tài khoản (gồm TK con), ví dụ 131, 331, 334, 141.</summary>
    public async Task<List<PartnerBalanceRow>> PartnerSummaryAsync(string account, DateOnly from, DateOnly to, CancellationToken ct = default)
    {
        var moves = await Movements(to).Where(m => m.Account.StartsWith(account))
            .GroupBy(m => m.PartnerId)
            .Select(g => new
            {
                PartnerId = g.Key,
                Before = g.Where(m => m.Date < from).Sum(m => m.Debit - m.Credit),
                Dr = g.Where(m => m.Date >= from).Sum(m => m.Debit),
                Cr = g.Where(m => m.Date >= from).Sum(m => m.Credit),
            }).ToListAsync(ct);
        var ob = await db.OpeningBalances.Where(o => o.AccountCode.StartsWith(account)).GroupBy(o => o.PartnerId)
            .Select(g => new { PartnerId = g.Key, Net = g.Sum(o => o.Debit - o.Credit) }).ToListAsync(ct);
        var partners = await db.Partners.AsNoTracking().ToDictionaryAsync(p => p.Id, ct);

        var cells = new Dictionary<Guid, (decimal open, decimal dr, decimal cr)>();
        foreach (var m in moves) { var k = m.PartnerId ?? Guid.Empty; var c = cells.GetValueOrDefault(k); cells[k] = (c.open + m.Before, c.dr + m.Dr, c.cr + m.Cr); }
        foreach (var o in ob) { var k = o.PartnerId ?? Guid.Empty; var c = cells.GetValueOrDefault(k); cells[k] = (c.open + o.Net, c.dr, c.cr); }

        return cells.Where(c => c.Value.open != 0 || c.Value.dr != 0 || c.Value.cr != 0)
            .Select(c =>
            {
                var p = c.Key == Guid.Empty ? null : partners.GetValueOrDefault(c.Key);
                var close = c.Value.open + c.Value.dr - c.Value.cr;
                return new PartnerBalanceRow(p?.Id, p?.Code ?? "", p?.Name ?? "(Không chi tiết đối tượng)", p?.TaxCode,
                    Math.Max(c.Value.open, 0), Math.Max(-c.Value.open, 0), c.Value.dr, c.Value.cr, Math.Max(close, 0), Math.Max(-close, 0));
            })
            .OrderBy(r => r.PartnerCode, StringComparer.Ordinal).ToList();
    }
}
