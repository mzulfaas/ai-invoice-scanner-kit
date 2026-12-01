using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Xunit;
using InvoiceApi.Data;
using InvoiceApi.Models;

namespace InvoiceApi.Tests;

public class InvoiceApiUnitTests
{
    private InvoiceDbContext CreateDb(string name)
    {
        var opts = new DbContextOptionsBuilder<InvoiceDbContext>()
            .UseInMemoryDatabase(name)
            .Options;
        var db = new InvoiceDbContext(opts);
        InvoiceDbContext.SeedSampleData(db);
        return db;
    }

    [Fact]
    public void DocumentParser_ExtractsStructuredLineItemsAndTotals()
    {
        var sampleOcr = @"
Vendor: Alpine Logistics GmbH
Invoice # INV-9901
Date: 2027-04-02
VAT: DE11223344
CEMENT-25 | Portland Cement 25kg Bag | 20 | 8.50
BRICK-PAL | Clay Brick Pallet | 2 | 120.00
Tax: 77.90
";
        var doc = DocumentParser.Parse(sampleOcr, DocumentType.Invoice);

        Assert.Equal("INV-9901", doc.DocumentNumber);
        Assert.Equal("Alpine Logistics GmbH", doc.VendorName);
        Assert.Equal(2, doc.LineItems.Count);
        Assert.Equal(410.00m, doc.Subtotal);
        Assert.Equal(77.90m, doc.TaxAmount);
        Assert.Equal(487.90m, doc.TotalAmount);
        Assert.True(doc.ConfidenceScore >= 0.90);
    }

    [Fact]
    public async Task DuplicateInvoiceHash_IsDetectedInDatabase()
    {
        var db = CreateDb(nameof(DuplicateInvoiceHash_IsDetectedInDatabase));
        var sampleOcr = "Vendor: Test Co\nInvoice # INV-DUP\nSKU1 | Item | 1 | 10.00";
        var doc1 = DocumentParser.Parse(sampleOcr, DocumentType.Invoice);
        var doc2 = DocumentParser.Parse(sampleOcr, DocumentType.Invoice);

        db.Documents.Add(doc1);
        await db.SaveChangesAsync();

        var exists = await db.Documents.AnyAsync(d => d.ContentHash == doc2.ContentHash);
        Assert.True(exists);
    }

    [Fact]
    public async Task ErpSync_MarksDocumentsAsExported()
    {
        var db = CreateDb(nameof(ErpSync_MarksDocumentsAsExported));
        var doc = DocumentParser.Parse("Vendor: SteelHub\nDelivery Note # DN-55\nSTL-1 | Beam | 5 | 40.00", DocumentType.DeliveryNote);
        db.Documents.Add(doc);
        await db.SaveChangesAsync();

        Assert.False(doc.ExportedToErp);
        doc.ExportedToErp = true;
        doc.ExportedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();

        var reloaded = await db.Documents.FirstAsync(d => d.Id == doc.Id);
        Assert.True(reloaded.ExportedToErp);
        Assert.NotNull(reloaded.ExportedAt);
    }
}
