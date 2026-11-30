using KeToan.Domain.Invoices;
using Microsoft.EntityFrameworkCore;

namespace KeToan.Api.Data;

public partial class AppDbContext
{
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<InvoiceLine> InvoiceLines => Set<InvoiceLine>();

    private static void ConfigureInvoices(ModelBuilder b)
    {
        b.Entity<Invoice>(e =>
        {
            e.ToTable("invoices");
            e.Property(x => x.Direction).HasConversion<string>().HasMaxLength(16);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
            e.Property(x => x.Series).HasMaxLength(16);
            e.Property(x => x.Number).HasMaxLength(16);
            e.Property(x => x.TemplateCode).HasMaxLength(8);
            e.Property(x => x.SellerTaxCode).HasMaxLength(20);
            e.Property(x => x.BuyerTaxCode).HasMaxLength(20);
            e.Property(x => x.Currency).HasMaxLength(3);
            e.Property(x => x.TotalBeforeTax).HasColumnType("numeric(19,0)");
            e.Property(x => x.TotalTax).HasColumnType("numeric(19,0)");
            e.Property(x => x.TotalAmount).HasColumnType("numeric(19,0)");
            // Một hóa đơn được xác định bởi MST người bán + ký hiệu mẫu + ký hiệu + số.
            e.HasIndex(x => new { x.Direction, x.SellerTaxCode, x.TemplateCode, x.Series, x.Number }).IsUnique();
            e.HasIndex(x => x.IssueDate);
            e.HasMany(x => x.Lines).WithOne().HasForeignKey(x => x.InvoiceId).OnDelete(DeleteBehavior.Cascade);
        });
        b.Entity<InvoiceLine>(e =>
        {
            e.ToTable("invoice_lines");
            e.Property(x => x.VatRate).HasMaxLength(16);
            e.Property(x => x.Amount).HasColumnType("numeric(19,4)");
        });
    }
}
