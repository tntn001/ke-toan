using KeToan.Domain.Accounting;
using Microsoft.EntityFrameworkCore;

namespace KeToan.Api.Data;

public partial class AppDbContext
{
    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<Partner> Partners => Set<Partner>();
    public DbSet<Project> Projects => Set<Project>();
    public DbSet<Voucher> Vouchers => Set<Voucher>();
    public DbSet<VoucherLine> VoucherLines => Set<VoucherLine>();
    public DbSet<OpeningBalance> OpeningBalances => Set<OpeningBalance>();
    public DbSet<FiscalPeriod> FiscalPeriods => Set<FiscalPeriod>();
    public DbSet<VoucherSequence> VoucherSequences => Set<VoucherSequence>();
    public DbSet<CompanySettings> CompanySettings => Set<CompanySettings>();

    private static void ConfigureAccounting(ModelBuilder b)
    {
        b.Entity<Account>(e =>
        {
            e.ToTable("accounts");
            e.HasKey(x => x.Code);
            e.Property(x => x.Code).HasMaxLength(16);
            e.Property(x => x.ParentCode).HasMaxLength(16);
            e.Property(x => x.Name).HasMaxLength(300);
            e.Property(x => x.Nature).HasConversion<string>().HasMaxLength(16);
            e.Ignore(x => x.Class);
        });
        b.Entity<Partner>(e =>
        {
            e.ToTable("partners");
            e.HasIndex(x => x.Code).IsUnique();
            e.HasIndex(x => x.TaxCode);
            e.Property(x => x.Code).HasMaxLength(32);
            e.Property(x => x.Name).HasMaxLength(300);
        });
        b.Entity<Project>(e =>
        {
            e.ToTable("projects");
            e.HasIndex(x => x.Code).IsUnique();
            e.Property(x => x.Code).HasMaxLength(32);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
        });
        b.Entity<Voucher>(e =>
        {
            e.ToTable("vouchers");
            e.HasIndex(x => x.Number).IsUnique();
            e.HasIndex(x => x.PostingDate);
            e.HasIndex(x => new { x.SourceType, x.SourceId });
            e.Property(x => x.Type).HasConversion<string>().HasMaxLength(24);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
            e.Property(x => x.Number).HasMaxLength(32);
            e.Property(x => x.Currency).HasMaxLength(3);
            e.Property(x => x.ExchangeRate).HasColumnType("numeric(19,6)");
            e.HasMany(x => x.Lines).WithOne().HasForeignKey(l => l.VoucherId).OnDelete(DeleteBehavior.Cascade);
            e.Ignore(x => x.TotalAmount);
        });
        b.Entity<VoucherLine>(e =>
        {
            e.ToTable("voucher_lines");
            e.HasIndex(x => x.DebitAccount);
            e.HasIndex(x => x.CreditAccount);
            e.HasOne<Account>().WithMany().HasForeignKey(x => x.DebitAccount).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Account>().WithMany().HasForeignKey(x => x.CreditAccount).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Partner>().WithMany().HasForeignKey(x => x.DebitPartnerId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Partner>().WithMany().HasForeignKey(x => x.CreditPartnerId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Project>().WithMany().HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.Amount).HasColumnType("numeric(19,0)");
        });
        b.Entity<OpeningBalance>(e =>
        {
            e.Property(x => x.Currency).HasMaxLength(3);
            e.ToTable("opening_balances");
            e.HasIndex(x => new { x.AccountCode, x.PartnerId, x.ProjectId }).IsUnique().AreNullsDistinct(false);
            e.HasOne<Account>().WithMany().HasForeignKey(x => x.AccountCode).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Partner>().WithMany().HasForeignKey(x => x.PartnerId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Project>().WithMany().HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<FiscalPeriod>(e =>
        {
            e.ToTable("fiscal_periods");
            e.HasKey(x => new { x.Year, x.Month });
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
        });
        b.Entity<VoucherSequence>(e =>
        {
            e.ToTable("voucher_sequences");
            e.HasKey(x => new { x.Type, x.Year });
            e.Property(x => x.Type).HasConversion<string>().HasMaxLength(24);
        });
        b.Entity<CompanySettings>(e =>
        {
            e.ToTable("company_settings");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
        });
    }
}
