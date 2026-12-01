using KeToan.Domain.Payroll;
using Microsoft.EntityFrameworkCore;

namespace KeToan.Api.Data;

public partial class AppDbContext
{
    public DbSet<LegalParameter> LegalParameters => Set<LegalParameter>();
    public DbSet<PitBracket> PitBrackets => Set<PitBracket>();
    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<PayrollRun> PayrollRuns => Set<PayrollRun>();
    public DbSet<PayrollLine> PayrollLines => Set<PayrollLine>();

    private static void ConfigurePayroll(ModelBuilder b)
    {
        b.Entity<LegalParameter>(e =>
        {
            e.ToTable("legal_parameters");
            e.HasIndex(x => new { x.Key, x.EffectiveFrom }).IsUnique();
            e.Property(x => x.Key).HasMaxLength(40);
        });
        b.Entity<PitBracket>(e =>
        {
            e.ToTable("pit_brackets");
            e.HasIndex(x => new { x.EffectiveFrom, x.Level }).IsUnique();
        });
        b.Entity<Employee>(e =>
        {
            e.ToTable("employees");
            e.HasIndex(x => x.Code).IsUnique();
            e.Property(x => x.Code).HasMaxLength(32);
            e.Property(x => x.FullName).HasMaxLength(200);
            e.Property(x => x.ContractType).HasConversion<string>().HasMaxLength(16);
            e.Property(x => x.PitMethod).HasConversion<string>().HasMaxLength(16);
            e.Property(x => x.ExpenseAccount).HasMaxLength(16);
            e.Property(x => x.PayableAccount).HasMaxLength(16);
        });
        b.Entity<PayrollRun>(e =>
        {
            e.ToTable("payroll_runs");
            e.HasIndex(x => new { x.Year, x.Month }).IsUnique();
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
            e.Property(x => x.ParamsJson).HasColumnType("jsonb");
            e.HasMany(x => x.Lines).WithOne().HasForeignKey(x => x.PayrollRunId).OnDelete(DeleteBehavior.Cascade);
        });
        b.Entity<PayrollLine>(e =>
        {
            e.ToTable("payroll_lines");
            e.Property(x => x.ContractType).HasConversion<string>().HasMaxLength(16);
            e.Property(x => x.PitMethod).HasConversion<string>().HasMaxLength(16);
            e.Ignore(x => x.EeInsurance);
            e.Ignore(x => x.ErInsurance);
        });
    }
}
