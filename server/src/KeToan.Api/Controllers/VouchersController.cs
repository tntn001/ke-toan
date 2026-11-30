using KeToan.Api.Accounting;
using KeToan.Api.Data;
using KeToan.Domain.Accounting;
using KeToan.Domain.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace KeToan.Api.Controllers;

public record VoucherListRow(Guid Id, VoucherType Type, string TypeName, string Number, DateOnly PostingDate, string Description,
    string? PartnerName, decimal Total, VoucherStatus Status, string? SourceType);

[ApiController]
[Route("api/vouchers")]
public class VouchersController(AppDbContext db, VoucherService service) : ControllerBase
{
    [HttpGet]
    [Authorize(Policy = Permissions.ViewAccounting)]
    public async Task<object> List([FromQuery] DateOnly? from, [FromQuery] DateOnly? to, [FromQuery] VoucherType? type,
        [FromQuery] VoucherStatus? status, [FromQuery] string? q, [FromQuery] Guid? partnerId, [FromQuery] int page = 1, [FromQuery] int pageSize = 50, CancellationToken ct = default)
    {
        pageSize = Math.Clamp(pageSize, 1, 500);
        var query = db.Vouchers.AsNoTracking();
        if (from is { } f) query = query.Where(v => v.PostingDate >= f);
        if (to is { } t) query = query.Where(v => v.PostingDate <= t);
        if (type is { } ty) query = query.Where(v => v.Type == ty);
        if (status is { } st) query = query.Where(v => v.Status == st);
        if (partnerId is { } pid) query = query.Where(v => v.PartnerId == pid || v.Lines.Any(l => l.DebitPartnerId == pid || l.CreditPartnerId == pid));
        if (!string.IsNullOrWhiteSpace(q))
        {
            var s = q.Trim().ToLower();
            query = query.Where(v => v.Number.ToLower().Contains(s) || v.Description.ToLower().Contains(s) || (v.PartnerName != null && v.PartnerName.ToLower().Contains(s)));
        }
        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(v => v.PostingDate).ThenByDescending(v => v.Number)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(v => new { v.Id, v.Type, v.Number, v.PostingDate, v.Description, v.PartnerName, Total = v.Lines.Sum(l => l.Amount), v.Status, v.SourceType })
            .ToListAsync(ct);
        return new
        {
            total,
            items = items.Select(v => new VoucherListRow(v.Id, v.Type, VoucherTypes.Name(v.Type), v.Number, v.PostingDate, v.Description, v.PartnerName, v.Total, v.Status, v.SourceType)),
        };
    }

    [HttpGet("{id:guid}")]
    [Authorize(Policy = Permissions.ViewAccounting)]
    public Task<Voucher> Get(Guid id, CancellationToken ct) => service.LoadAsync(id, ct);

    [HttpPost]
    [Authorize(Policy = Permissions.EditAccounting)]
    public async Task<Voucher> Create(VoucherInput input, CancellationToken ct)
    {
        if (input.Post) EnsurePostPermission();
        return await service.CreateAsync(input with { SourceType = null, SourceId = null }, ct);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = Permissions.EditAccounting)]
    public async Task<Voucher> Update(Guid id, VoucherInput input, CancellationToken ct)
    {
        if (input.Post) EnsurePostPermission();
        return await service.UpdateAsync(id, input, ct);
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = Permissions.EditAccounting)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await service.DeleteAsync(id, ct);
        return NoContent();
    }

    [HttpPost("{id:guid}/post")]
    [Authorize(Policy = Permissions.PostVouchers)]
    public Task<Voucher> Post(Guid id, CancellationToken ct) => service.PostAsync(id, ct);

    [HttpPost("{id:guid}/unpost")]
    [Authorize(Policy = Permissions.PostVouchers)]
    public Task<Voucher> Unpost(Guid id, CancellationToken ct) => service.UnpostAsync(id, ct);

    [HttpGet("types")]
    [Authorize(Policy = Permissions.ViewAccounting)]
    public IEnumerable<object> Types() =>
        Enum.GetValues<VoucherType>().Select(t => new { value = t.ToString(), label = VoucherTypes.Name(t), prefix = VoucherTypes.Prefix(t) });

    private void EnsurePostPermission()
    {
        if (!User.IsInRole(nameof(Role.Admin)) && !User.IsInRole(nameof(Role.ChiefAccountant)) && !User.IsInRole(nameof(Role.Accountant)))
            throw new Domain.Common.DomainException("Bạn không có quyền ghi sổ.");
    }
}
