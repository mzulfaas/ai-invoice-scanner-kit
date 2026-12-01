using Microsoft.EntityFrameworkCore;
using InvoiceApi.Models;

namespace InvoiceApi.Data;

public class InvoiceDbContext : DbContext
{
    public InvoiceDbContext(DbContextOptions<InvoiceDbContext> options) : base(options) { }

    public DbSet<ScannedDocument> Documents => Set<ScannedDocument>();
    public DbSet<DocumentLineItem> LineItems => Set<DocumentLineItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.Entity<ScannedDocument>()
            .HasIndex(d => d.ContentHash)
            .IsUnique();
    }

    public static void SeedSampleData(InvoiceDbContext db)
    {
        if (db.Documents.Any()) return;

        var doc = new ScannedDocument
        {
            DocumentNumber = "INV-2027-0419",
            Type = DocumentType.Invoice,
            VendorName = "Nordic Timber & Logistics GmbH",
            VendorTaxId = "DE298441029",
            IssueDate = "2027-03-14",
            Currency = "EUR",
            Subtotal = 1240.00m,
            TaxAmount = 235.60m,
            TotalAmount = 1475.60m,
            ConfidenceScore = 0.96,
            ContentHash = "SEED_HASH_INV_2027_0419",
            ExportedToErp = true,
            ExportedAt = DateTime.UtcNow.AddHours(-3),
            LineItems = new List<DocumentLineItem>
            {
                new DocumentLineItem { Sku = "PAL-EU-01", Description = "Euro-Pallet Reinforced Grade A", Quantity = 40, UnitPrice = 18.50m, LineTotal = 740.00m },
                new DocumentLineItem { Sku = "STR-HD-50", Description = "Heavy-Duty Steel Strapping Roll", Quantity = 10, UnitPrice = 50.00m, LineTotal = 500.00m }
            }
        };

        db.Documents.Add(doc);
        db.SaveChanges();
    }
}
