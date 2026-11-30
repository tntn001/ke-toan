using System.Text.Json;
using KeToan.Api.Data;
using KeToan.Domain.Payroll;
using Microsoft.EntityFrameworkCore;

namespace KeToan.Api.Payroll;

/// <summary>Thêm tham số pháp lý và biểu thuế TNCN từ file seed nếu chưa có (không ghi đè dòng người dùng đã sửa).</summary>
public static class ParamSeeder
{
    private record SeedParam(string Key, DateOnly From, decimal Value, string Source, bool Verified, string? Note);
    private record SeedBrackets(DateOnly From, string Source, bool Verified, List<List<decimal?>> Levels);
    private record SeedFile(List<SeedParam> Parameters, List<SeedBrackets> PitBrackets);

    public static async Task SeedAsync(AppDbContext db, CancellationToken ct = default)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Data", "Seed", "legal-params.json");
        var file = JsonSerializer.Deserialize<SeedFile>(await File.ReadAllTextAsync(path, ct), new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        var existing = (await db.LegalParameters.Select(p => new { p.Key, p.EffectiveFrom }).ToListAsync(ct))
            .Select(x => (x.Key, x.EffectiveFrom)).ToHashSet();
        foreach (var p in file.Parameters.Where(p => !existing.Contains((p.Key, p.From))))
            db.LegalParameters.Add(new LegalParameter { Key = p.Key, EffectiveFrom = p.From, Value = p.Value, Source = p.Source, Verified = p.Verified, Note = p.Note });
        var bracketDates = (await db.PitBrackets.Select(b => b.EffectiveFrom).Distinct().ToListAsync(ct)).ToHashSet();
        foreach (var set in file.PitBrackets.Where(s => !bracketDates.Contains(s.From)))
            for (var i = 0; i < set.Levels.Count; i++)
                db.PitBrackets.Add(new PitBracket { EffectiveFrom = set.From, Level = i + 1, UpTo = set.Levels[i][0], Rate = set.Levels[i][1]!.Value, Source = set.Source, Verified = set.Verified });
        await db.SaveChangesAsync(ct);
    }

    public static async Task<ParamSet> ResolveAsync(AppDbContext db, DateOnly at, CancellationToken ct) =>
        ParamSet.Resolve(await db.LegalParameters.AsNoTracking().ToListAsync(ct), await db.PitBrackets.AsNoTracking().ToListAsync(ct), at);
}
