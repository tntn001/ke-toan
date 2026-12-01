using KeToan.Api.Data;
using KeToan.Api.Ocr;
using KeToan.Domain.Common;
using KeToan.Domain.Identity;
using KeToan.Domain.Ocr;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace KeToan.Api.Controllers;

/// <summary>Nhận dạng chứng từ (OCR cục bộ).</summary>
[ApiController]
[Route("api/ocr")]
public class OcrController(OcrService ocr, AppDbContext db) : ControllerBase
{
    private const long MaxBytes = 20 * 1024 * 1024;

    [HttpGet("status")]
    [Authorize(Policy = Permissions.ViewAccounting)]
    public Task<OcrStatus> Status(CancellationToken ct) => ocr.StatusAsync(ct);

    /// <summary>Đọc chữ trong ảnh/PDF và gợi ý các trường hóa đơn.</summary>
    [HttpPost]
    [Authorize(Policy = Permissions.EditAccounting)]
    [RequestSizeLimit(MaxBytes + 1024 * 1024)]
    public async Task<object> Recognize(IFormFile file, CancellationToken ct)
    {
        if (file is null || file.Length == 0) throw new DomainException("Chưa chọn file.");
        if (file.Length > MaxBytes) throw new DomainException("File lớn hơn 20 MB.");
        await using var s = file.OpenReadStream();
        var text = await ocr.RecognizeAsync(s, file.FileName, ct);
        var ownTax = await db.CompanySettings.AsNoTracking().Select(c => c.TaxCode).FirstOrDefaultAsync(ct);
        return new { fileName = file.FileName, text, fields = InvoiceTextParser.Parse(text, ownTax) };
    }

    /// <summary>Phân tích lại văn bản (sau khi người dùng sửa văn bản OCR).</summary>
    [HttpPost("parse")]
    [Authorize(Policy = Permissions.EditAccounting)]
    public async Task<OcrInvoiceFields> Parse([FromBody] ParseInput input, CancellationToken ct)
    {
        var ownTax = await db.CompanySettings.AsNoTracking().Select(c => c.TaxCode).FirstOrDefaultAsync(ct);
        return InvoiceTextParser.Parse(input.Text ?? "", ownTax);
    }

    public record ParseInput(string? Text);
}
