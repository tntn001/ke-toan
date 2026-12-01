using KeToan.Domain.Fx;
using Microsoft.EntityFrameworkCore;

namespace KeToan.Api.Data;

public partial class AppDbContext
{
    public DbSet<ExchangeRate> ExchangeRates => Set<ExchangeRate>();

    private static void ConfigureFx(ModelBuilder b)
    {
        b.Entity<ExchangeRate>(e =>
        {
            e.ToTable("exchange_rates");
            e.HasIndex(x => new { x.Currency, x.Date }).IsUnique();
            e.Property(x => x.Currency).HasMaxLength(3);
            e.Property(x => x.BuyRate).HasColumnType("numeric(19,4)");
            e.Property(x => x.SellRate).HasColumnType("numeric(19,4)");
            e.Property(x => x.Source).HasMaxLength(100);
        });
    }
}
