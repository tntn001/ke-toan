using KeToan.Domain.Assets;
using Microsoft.EntityFrameworkCore;

namespace KeToan.Api.Data;

public partial class AppDbContext
{
    public DbSet<Asset> Assets => Set<Asset>();
    public DbSet<DepreciationEntry> DepreciationEntries => Set<DepreciationEntry>();

    private static void ConfigureAssets(ModelBuilder b)
    {
        b.Entity<Asset>(e =>
        {
            e.ToTable("assets");
            e.HasIndex(x => x.Code).IsUnique();
            e.Property(x => x.Code).HasMaxLength(32);
            e.Property(x => x.Name).HasMaxLength(300);
            e.Property(x => x.Kind).HasConversion<string>().HasMaxLength(16);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
            e.Property(x => x.Cost).HasColumnType("numeric(19,0)");
            e.Property(x => x.OpeningAccumulated).HasColumnType("numeric(19,0)");
            e.Ignore(x => x.CreditAccount);
        });
        b.Entity<DepreciationEntry>(e =>
        {
            e.ToTable("depreciation_entries");
            e.HasIndex(x => new { x.AssetId, x.Year, x.Month }).IsUnique();
            e.HasIndex(x => x.VoucherId);
            e.Property(x => x.Amount).HasColumnType("numeric(19,0)");
        });
    }
}
