using System.Text.Json;
using KeToan.Api.Data;
using KeToan.Domain.Accounting;
using Microsoft.EntityFrameworkCore;

namespace KeToan.Api.Accounting;

/// <summary>Nạp hệ thống tài khoản TT99 lần đầu (chỉ khi bảng trống) và cấu hình đơn vị mặc định.</summary>
public static class AccountSeeder
{
    private record SeedFile(string Source, List<SeedAccount> Accounts);
    private record SeedAccount(string Code, string Name, string? ParentCode, int Level, BalanceNature Nature,
        bool TrackPartner, bool TrackProject, bool IsForeignCurrency, bool IsSystem, string? Note);

    public static async Task SeedAsync(AppDbContext db, CancellationToken ct = default)
    {
        if (!await db.CompanySettings.AnyAsync(ct)) db.CompanySettings.Add(new CompanySettings());
        if (await db.Accounts.AnyAsync(ct)) { await db.SaveChangesAsync(ct); return; }

        var path = Path.Combine(AppContext.BaseDirectory, "Data", "Seed", "tt99-accounts.json");
        var file = JsonSerializer.Deserialize<SeedFile>(await File.ReadAllTextAsync(path, ct),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true, Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() } })!;
        // Accounts that do not apply to a single-member/multi-member LLC providing services start inactive
        // (they stay in the chart and can be activated). Only active children make a parent non-postable.
        static bool Inactive(string code) => code is "41111" or "41112" || code.StartsWith("2151");
        var parents = file.Accounts.Where(a => a.ParentCode != null && !Inactive(a.Code)).Select(a => a.ParentCode!).ToHashSet();
        db.Accounts.AddRange(file.Accounts.Select(a => new Account
        {
            Code = a.Code, Name = a.Name, ParentCode = a.ParentCode, Level = a.Level, Nature = a.Nature,
            TrackPartner = a.TrackPartner, TrackProject = a.TrackProject, IsForeignCurrency = a.IsForeignCurrency,
            IsSystem = a.IsSystem, Note = Inactive(a.Code) ? "Không áp dụng cho công ty TNHH (có thể kích hoạt lại)" : a.Note,
            HasChildren = parents.Contains(a.Code), IsActive = !Inactive(a.Code),
        }));
        await db.SaveChangesAsync(ct);
    }
}
