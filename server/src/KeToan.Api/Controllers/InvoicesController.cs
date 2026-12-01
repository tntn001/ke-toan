using System.Text;
using KeToan.Api.Data;
using KeToan.Api.Invoices;
using KeToan.Domain.Common;
using KeToan.Domain.Identity;
using KeToan.Domain.Invoices;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace KeToan.Api.Controllers;

public record InvoiceRow(Guid Id, InvoiceDirection Direction, string? TemplateCode, string Series, string Number, DateOnly IssueDate,
    string SellerTaxCode, string SellerName, string? BuyerTaxCode, string? BuyerName, string Currency,
    decimal TotalBeforeTax, decimal TotalTax, decimal TotalAmount, InvoiceStatus Status, Guid? VoucherId, string? VoucherNumber, string? Note);

[ApiController]
[Route("api/invoices")]
public class InvoicesController(AppDbContext db, InvoiceService service) : ControllerBase
{
    private const long MaxFileBytes = 5 * 1024 * 1024;

    [HttpGet]
    [Authorize(Policy = Permissions.ViewAccounting)]
    public async Task<List<InvoiceRow>> List([FromQuery] InvoiceDirection direction = InvoiceDirection.Purchase, [FromQuery] DateOnly? from = null,
        [FromQuery] DateOnly? to = null, [FromQuery] InvoiceStatus? status = null, [FromQuery] string? q = null, CancellationToken ct = default)
    {
        var query = db.Invoices.AsNoTracking().Where(i => i.Direction == direction);
        if (from is { } f) query = query.Where(i => i.IssueDate >= f);
        if (to is { } t) query = query.Where(i => i.IssueDate <= t);
        if (status is { } s) query = query.Where(i => i.Status == s);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var k = q.Trim().ToLower();
            query = query.Where(i => i.Number.Contains(k) || i.SellerName.ToLower().Contains(k) || i.SellerTaxCode.Contains(k)
                                     || (i.BuyerName != null && i.BuyerName.ToLower().Contains(k)) || (i.BuyerTaxCode != null && i.BuyerTaxCode.Contains(k)));
        }
        return await query.OrderByDescending(i => i.IssueDate).ThenByDescending(i => i.Number)
            .Select(i => new InvoiceRow(i.Id, i.Direction, i.TemplateCode, i.Series, i.Number, i.IssueDate, i.SellerTaxCode, i.SellerName,
                i.BuyerTaxCode, i.BuyerName, i.Currency, i.TotalBeforeTax, i.TotalTax, i.TotalAmount, i.Status, i.VoucherId,
                db.Vouchers.Where(v => v.Id == i.VoucherId).Select(v => v.Number).FirstOrDefault(), i.Note))
            .ToListAsync(ct);
    }

    [HttpGet("{id:guid}")]
    [Authorize(Policy = Permissions.ViewAccounting)]
    public async Task<object> Get(Guid id, CancellationToken ct)
    {
        var i = await db.Invoices.AsNoTracking().Include(x => x.Lines.OrderBy(l => l.LineNo)).FirstOrDefaultAsync(x => x.Id == id, ct)
                ?? throw new DomainException("Không tìm thấy hóa đơn.", "not_found");
        return new
        {
            i.Id, i.Direction, i.TemplateCode, i.Series, i.Number, i.IssueDate, i.TaxAuthorityCode, i.SellerTaxCode, i.SellerName, i.SellerAddress,
            i.BuyerTaxCode, i.BuyerName, i.BuyerAddress, i.Currency, i.ExchangeRate, i.TotalBeforeTax, i.TotalTax, i.TotalAmount, i.PaymentMethod,
            i.Status, i.PartnerId, i.VoucherId, i.FileName, i.Note, i.Lines,
            byRate = i.ByRate().Select(r => new { rate = r.Rate, amount = r.Amount, tax = r.Tax }),
        };
    }

    /// <summary>Nhập một hoặc nhiều file XML hóa đơn điện tử.</summary>
    [HttpPost("import")]
    [Authorize(Policy = Permissions.EditAccounting)]
    [RequestSizeLimit(50 * 1024 * 1024)]
    public async Task<List<ImportResult>> Import([FromForm] List<IFormFile> files, [FromQuery] InvoiceDirection direction = InvoiceDirection.Purchase, CancellationToken ct = default)
    {
        if (files.Count == 0) throw new DomainException("Chưa chọn file.");
        var results = new List<ImportResult>();
        foreach (var f in files)
        {
            if (!f.FileName.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
            { results.Add(new(f.FileName, false, null, "Chỉ nhận file .xml.", [])); continue; }
            if (f.Length > MaxFileBytes) { results.Add(new(f.FileName, false, null, "File lớn hơn 5 MB.", [])); continue; }
            using var reader = new StreamReader(f.OpenReadStream(), Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
            results.Add(await service.ImportXmlAsync(f.FileName, await reader.ReadToEndAsync(ct), direction, ct));
        }
        return results;
    }

    /// <summary>Nhập tay hóa đơn đầu vào (từ OCR bản in, bản scan).</summary>
    [HttpPost("manual")]
    [Authorize(Policy = Permissions.EditAccounting)]
    public Task<ImportResult> Manual(ManualInvoiceInput input, CancellationToken ct) => service.CreateManualAsync(input, ct);

    [HttpPost("{id:guid}/book")]
    [Authorize(Policy = Permissions.EditAccounting)]
    public async Task<object> Book(Guid id, BookInvoiceInput input, CancellationToken ct)
    {
        if (input.Post && !User.IsInRole(nameof(Role.Admin)) && !User.IsInRole(nameof(Role.ChiefAccountant)) && !User.IsInRole(nameof(Role.Accountant)))
            throw new DomainException("Bạn không có quyền ghi sổ.");
        var v = await service.BookAsync(id, input, ct);
        return new { v.Id, v.Number };
    }

    [HttpPost("{id:guid}/status")]
    [Authorize(Policy = Permissions.EditAccounting)]
    public async Task<IActionResult> SetStatus(Guid id, [FromQuery] bool excluded, [FromQuery] string? note, CancellationToken ct)
    {
        var i = await db.Invoices.FindAsync([id], ct) ?? throw new DomainException("Không tìm thấy hóa đơn.", "not_found");
        if (i.Status == InvoiceStatus.Booked) throw new DomainException("Hóa đơn đã hạch toán. Xóa chứng từ trước.", "conflict");
        i.Status = excluded ? InvoiceStatus.Excluded : InvoiceStatus.New;
        if (note is not null) i.Note = note;
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = Permissions.EditAccounting)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var i = await db.Invoices.FindAsync([id], ct) ?? throw new DomainException("Không tìm thấy hóa đơn.", "not_found");
        if (i.Status == InvoiceStatus.Booked) throw new DomainException("Hóa đơn đã hạch toán. Xóa chứng từ trước.", "conflict");
        db.Invoices.Remove(i);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpGet("{id:guid}/xml")]
    [Authorize(Policy = Permissions.ViewAccounting)]
    public async Task<IActionResult> Xml(Guid id, CancellationToken ct)
    {
        var i = await db.Invoices.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new DomainException("Không tìm thấy hóa đơn.", "not_found");
        return File(Encoding.UTF8.GetBytes(i.RawXml ?? ""), "application/xml", i.FileName ?? $"{i.Series}_{i.Number}.xml");
    }
}
