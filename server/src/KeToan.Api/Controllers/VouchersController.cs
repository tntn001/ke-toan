using KeToan.Api.Infrastructure;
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

    /// <summary>Nhập chứng từ hàng loạt từ file Excel. commit=false: chỉ kiểm tra, không lưu.</summary>
    [HttpPost("import-excel")]
    [Authorize(Policy = Permissions.EditAccounting)]
    public async Task<VoucherImportResult> ImportExcel(IFormFile file, [FromQuery] bool commit, [FromServices] VoucherImport import, CancellationToken ct)
    {
        await using var s = file.OpenReadStream();
        return await import.RunAsync(ExcelImport.Read(s, VoucherImport.Required), commit, ct);
    }

    /// <summary>Nhập chứng từ hàng loạt từ Google Sheets.</summary>
    [HttpPost("import-sheet")]
    [Authorize(Policy = Permissions.EditAccounting)]
    public async Task<VoucherImportResult> ImportSheet(SheetRef input, [FromQuery] bool commit, [FromServices] VoucherImport import, [FromServices] IGoogleSheets sheets, CancellationToken ct) =>
        await import.RunAsync(ExcelImport.FromGrid(await sheets.ReadAsync(input.Spreadsheet, input.Range ?? "", ct), VoucherImport.Required), commit, ct);

    /// <summary>File mẫu nhập chứng từ.</summary>
    [HttpGet("import-template")]
    [Authorize(Policy = Permissions.ViewAccounting)]
    public IActionResult ImportTemplate() => ExcelExport.File("MauNhapChungTu.xlsx", "MẪU NHẬP CHỨNG TỪ",
        "Mỗi dòng một định khoản. Các dòng liên tiếp cùng Số CT gốc gộp thành một chứng từ. Loại: NVK, PT, PC, BC, BN, BH, MH.",
        new[] { new[] { "05/01/2026", "PC", "PC-001", "Mua văn phòng phẩm", "6423", "1111", "350000", "", "", "" },
                new[] { "06/01/2026", "BC", "", "Khách hàng thanh toán", "1121", "131", "15000000", "", "KH001", "" } },
        Col(0, "Ngày", 12), Col(1, "Loại", 7), Col(2, "Số CT gốc", 12), Col(3, "Diễn giải", 36), Col(4, "TK Nợ", 9), Col(5, "TK Có", 9), Col(6, "Số tiền", 16),
        Col(7, "Mã đối tượng Nợ", 16), Col(8, "Mã đối tượng Có", 16), Col(9, "Mã dự án", 12));

    private static ExcelColumn<string[]> Col(int i, string h, double w) => new(h, r => i == 6 && decimal.TryParse(r[i], out var d) ? d : r[i], i == 6, w);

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
