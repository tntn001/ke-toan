using KeToan.Api.Data;
using KeToan.Domain.Common;
using KeToan.Domain.Identity;
using KeToan.Domain.Legal;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace KeToan.Api.Controllers;

public record LegalDocumentInput(string Number, string Title, string Field, DateOnly? EffectiveFrom, DateOnly? EffectiveTo, string? Url, string? Note, bool Verified);

/// <summary>Danh mục văn bản pháp luật để tra cứu.</summary>
[ApiController]
[Route("api/legal-documents")]
[Authorize]
public class LegalDocumentsController(AppDbContext db, TimeProvider clock) : ControllerBase
{
    [HttpGet]
    public async Task<IEnumerable<object>> List(CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(clock.GetLocalNow().DateTime);
        var docs = await db.LegalDocuments.AsNoTracking().OrderBy(d => d.Field).ThenByDescending(d => d.EffectiveFrom).ToListAsync(ct);
        return docs.Select(d => new { d.Id, d.Number, d.Title, d.Field, d.EffectiveFrom, d.EffectiveTo, d.Url, d.Note, d.Verified, status = d.StatusAt(today) });
    }

    [HttpPost]
    [Authorize(Policy = Permissions.ManageSettings)]
    public async Task<LegalDocument> Create(LegalDocumentInput i, CancellationToken ct)
    {
        var d = new LegalDocument { Number = "", Title = "", Field = "" };
        await ApplyAsync(d, i, ct);
        db.LegalDocuments.Add(d);
        await db.SaveChangesAsync(ct);
        return d;
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = Permissions.ManageSettings)]
    public async Task<LegalDocument> Update(Guid id, LegalDocumentInput i, CancellationToken ct)
    {
        var d = await db.LegalDocuments.FindAsync([id], ct) ?? throw new DomainException("Không tìm thấy văn bản.", "not_found");
        await ApplyAsync(d, i, ct);
        await db.SaveChangesAsync(ct);
        return d;
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = Permissions.ManageSettings)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var d = await db.LegalDocuments.FindAsync([id], ct) ?? throw new DomainException("Không tìm thấy văn bản.", "not_found");
        db.LegalDocuments.Remove(d);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    private async Task ApplyAsync(LegalDocument d, LegalDocumentInput i, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(i.Number) || string.IsNullOrWhiteSpace(i.Title) || string.IsNullOrWhiteSpace(i.Field))
            throw new DomainException("Nhập số hiệu, tên và lĩnh vực của văn bản.");
        var number = i.Number.Trim();
        if (await db.LegalDocuments.AnyAsync(x => x.Number == number && x.Id != d.Id, ct))
            throw new DomainException($"Đã có văn bản số {number}.");
        if (i.EffectiveFrom is { } f && i.EffectiveTo is { } t && t <= f)
            throw new DomainException("Ngày hết hiệu lực phải sau ngày có hiệu lực.");
        var url = i.Url?.Trim();
        if (!string.IsNullOrEmpty(url) && !(Uri.TryCreate(url, UriKind.Absolute, out var u) && (u.Scheme == "https" || u.Scheme == "http")))
            throw new DomainException("Đường dẫn phải bắt đầu bằng http:// hoặc https://.");
        d.Number = number; d.Title = i.Title.Trim(); d.Field = i.Field.Trim();
        d.EffectiveFrom = i.EffectiveFrom; d.EffectiveTo = i.EffectiveTo;
        d.Url = string.IsNullOrEmpty(url) ? null : url; d.Note = i.Note?.Trim(); d.Verified = i.Verified;
    }
}
