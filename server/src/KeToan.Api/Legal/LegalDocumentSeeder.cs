using System.Text.Json;
using KeToan.Api.Data;
using KeToan.Domain.Legal;
using Microsoft.EntityFrameworkCore;

namespace KeToan.Api.Legal;

/// <summary>Thêm văn bản pháp luật từ file seed nếu chưa có số hiệu đó (không ghi đè chỉnh sửa của người dùng).</summary>
public static class LegalDocumentSeeder
{
    private record SeedDoc(string Number, string Title, string Field, DateOnly? From, DateOnly? To, string? Url, string? Note, bool Verified);

    public static async Task SeedAsync(AppDbContext db, CancellationToken ct = default)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Data", "Seed", "legal-documents.json");
        var docs = JsonSerializer.Deserialize<List<SeedDoc>>(await File.ReadAllTextAsync(path, ct), new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        var existing = (await db.LegalDocuments.Select(d => d.Number).ToListAsync(ct)).ToHashSet();
        foreach (var d in docs.Where(d => !existing.Contains(d.Number)))
            db.LegalDocuments.Add(new LegalDocument
            {
                Number = d.Number, Title = d.Title, Field = d.Field, EffectiveFrom = d.From, EffectiveTo = d.To, Url = d.Url, Note = d.Note, Verified = d.Verified,
            });
        await db.SaveChangesAsync(ct);
    }
}
