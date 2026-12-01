using KeToan.Domain.Identity;
using Microsoft.EntityFrameworkCore;

namespace KeToan.Api.Data;

public partial class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<User>(e =>
        {
            e.ToTable("users");
            e.HasIndex(x => x.Username).IsUnique();
            e.Property(x => x.Username).HasMaxLength(64);
            e.Property(x => x.FullName).HasMaxLength(200);
            e.Property(x => x.Role).HasConversion<string>().HasMaxLength(32);
        });
        b.Entity<RefreshToken>(e =>
        {
            e.ToTable("refresh_tokens");
            e.HasIndex(x => x.TokenHash).IsUnique();
            e.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });
        b.Entity<AuditLog>(e =>
        {
            e.ToTable("audit_logs");
            e.HasIndex(x => x.At);
            e.HasIndex(x => new { x.Entity, x.EntityId });
            e.Property(x => x.Changes).HasColumnType("jsonb");
        });

        ConfigureAccounting(b);
        ConfigureInvoices(b);
        ConfigurePayroll(b);
        ConfigureAssets(b);
        ConfigureLegal(b);
        ConfigureFx(b);
        OnModelCreatingPartial(b);

        // Money and FX rates: fixed-point decimals everywhere (never float).
        foreach (var p in b.Model.GetEntityTypes().SelectMany(t => t.GetProperties())
                     .Where(p => p.ClrType == typeof(decimal) || p.ClrType == typeof(decimal?)))
        {
            if (p.GetColumnType() is null) p.SetColumnType("numeric(19,4)");
        }
    }

    partial void OnModelCreatingPartial(ModelBuilder b);
}
