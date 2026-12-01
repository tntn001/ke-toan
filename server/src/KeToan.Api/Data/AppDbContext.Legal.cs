using KeToan.Domain.Legal;
using Microsoft.EntityFrameworkCore;

namespace KeToan.Api.Data;

public partial class AppDbContext
{
    public DbSet<LegalDocument> LegalDocuments => Set<LegalDocument>();

    private static void ConfigureLegal(ModelBuilder b)
    {
        b.Entity<LegalDocument>(e =>
        {
            e.ToTable("legal_documents");
            e.HasIndex(x => x.Number).IsUnique();
            e.Property(x => x.Number).HasMaxLength(64);
            e.Property(x => x.Title).HasMaxLength(500);
            e.Property(x => x.Field).HasMaxLength(64);
            e.Property(x => x.Url).HasMaxLength(1000);
        });
    }
}
