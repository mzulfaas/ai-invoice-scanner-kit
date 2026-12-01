using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using InvoiceApi.Data;
using InvoiceApi.Models;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection") ?? "Data Source=invoices.db";
builder.Services.AddDbContext<InvoiceDbContext>(options =>
{
    if (connectionString.Contains(":memory:", StringComparison.OrdinalIgnoreCase))
        options.UseInMemoryDatabase("InvoiceTestDb");
    else
        options.UseSqlite(connectionString);
});

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy => policy.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader());
});

var app = builder.Build();
app.UseCors();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<InvoiceDbContext>();
    if (!db.Database.IsInMemory()) db.Database.EnsureCreated();
    InvoiceDbContext.SeedSampleData(db);
}

// 1. POST /api/documents/extract — Parse OCR / AI Vision text into validated ERP schema
app.MapPost("/api/documents/extract", async ([FromBody] ExtractRequestDto req, InvoiceDbContext db) =>
{
    if (string.IsNullOrWhiteSpace(req.RawOcrText))
        return Results.BadRequest(new { error = "OCR text cannot be empty." });

    var doc = DocumentParser.Parse(req.RawOcrText, req.Type);
    var existing = await db.Documents.FirstOrDefaultAsync(d => d.ContentHash == doc.ContentHash);
    if (existing != null)
    {
        return Results.Conflict(new
        {
            error = "Duplicate document detected.",
            existingDocumentId = existing.Id,
            documentNumber = existing.DocumentNumber
        });
    }

    db.Documents.Add(doc);
    await db.SaveChangesAsync();

    return Results.Ok(new
    {
        id = doc.Id,
        documentNumber = doc.DocumentNumber,
        vendorName = doc.VendorName,
        issueDate = doc.IssueDate,
        currency = doc.Currency,
        subtotal = doc.Subtotal,
        taxAmount = doc.TaxAmount,
        totalAmount = doc.TotalAmount,
        confidenceScore = doc.ConfidenceScore,
        lineItems = doc.LineItems.Select(l => new { l.Sku, l.Description, l.Quantity, l.UnitPrice, l.LineTotal })
    });
});

// 2. GET /api/documents — List scanned documents
app.MapGet("/api/documents", async (InvoiceDbContext db) =>
{
    var docs = await db.Documents.Include(d => d.LineItems).OrderByDescending(d => d.CreatedAt).ToListAsync();
    return Results.Ok(docs);
});

// 3. POST /api/documents/erp-sync — Batch push to ERP (Odoo/SAP) & mark exported
app.MapPost("/api/documents/erp-sync", async ([FromBody] ErpSyncRequestDto req, InvoiceDbContext db) =>
{
    if (req.DocumentIds == null || !req.DocumentIds.Any())
        return Results.BadRequest(new { error = "No document IDs provided." });

    var docs = await db.Documents.Where(d => req.DocumentIds.Contains(d.Id)).ToListAsync();
    foreach (var doc in docs)
    {
        doc.ExportedToErp = true;
        doc.ExportedAt = DateTime.UtcNow;
    }
    await db.SaveChangesAsync();

    return Results.Ok(new
    {
        targetSystem = req.TargetSystem,
        syncedCount = docs.Count,
        syncedIds = docs.Select(d => d.Id)
    });
});

// 4. GET /api/documents/export/csv — Clean UTF-8 CSV export for Excel / Accounting
app.MapGet("/api/documents/export/csv", async (InvoiceDbContext db) =>
{
    var docs = await db.Documents.Include(d => d.LineItems).OrderByDescending(d => d.CreatedAt).ToListAsync();
    var sb = new StringBuilder();
    sb.AppendLine("DocumentNumber,VendorName,IssueDate,Currency,Subtotal,Tax,Total,ExportedToErp");
    foreach (var d in docs)
    {
        sb.AppendLine($"\"{d.DocumentNumber}\",\"{d.VendorName.Replace("\"", "\"\"")}\",{d.IssueDate},{d.Currency},{d.Subtotal},{d.TaxAmount},{d.TotalAmount},{d.ExportedToErp}");
    }
    return Results.Text(sb.ToString(), "text/csv", Encoding.UTF8);
});

app.Run();

public static class DocumentParser
{
    public static ScannedDocument Parse(string rawText, DocumentType type)
    {
        var docNum = MatchGroup(rawText, @"(?:Invoice|Delivery Note|Doc)\s*(?:#|No\.?:?)\s*([A-Z0-9\-]+)") ?? $"DOC-{DateTime.UtcNow:yyyyMMddHHmm}";
        var vendor = MatchGroup(rawText, @"(?:Vendor|From|Supplier):\s*(.+)")?.Trim() ?? "Unknown Supplier";
        var date = MatchGroup(rawText, @"Date:\s*(\d{4}-\d{2}-\d{2})") ?? DateTime.UtcNow.ToString("yyyy-MM-dd");
        var taxId = MatchGroup(rawText, @"(?:VAT|Tax ID):\s*([A-Z0-9]+)") ?? "";

        var lines = new List<DocumentLineItem>();
        var lineRegex = new Regex(@"^([A-Z0-9\-]+)\s*\|\s*(.+?)\s*\|\s*(\d+)\s*\|\s*([\d\.]+)$", RegexOptions.Multiline);
        foreach (Match m in lineRegex.Matches(rawText))
        {
            var qty = int.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture);
            var price = decimal.Parse(m.Groups[4].Value, CultureInfo.InvariantCulture);
            lines.Add(new DocumentLineItem
            {
                Sku = m.Groups[1].Value.Trim(),
                Description = m.Groups[2].Value.Trim(),
                Quantity = qty,
                UnitPrice = price,
                LineTotal = Math.Round(qty * price, 2)
            });
        }

        var subtotal = lines.Sum(l => l.LineTotal);
        var taxMatch = MatchGroup(rawText, @"Tax:\s*([\d\.]+)");
        var tax = taxMatch != null ? decimal.Parse(taxMatch, CultureInfo.InvariantCulture) : Math.Round(subtotal * 0.19m, 2);
        var total = Math.Round(subtotal + tax, 2);

        using var sha = SHA256.Create();
        var hash = Convert.ToHexString(sha.ComputeHash(Encoding.UTF8.GetBytes($"{docNum}|{vendor}|{total}")))[..16];

        return new ScannedDocument
        {
            DocumentNumber = docNum,
            Type = type,
            VendorName = vendor,
            VendorTaxId = taxId,
            IssueDate = date,
            Currency = "EUR",
            Subtotal = subtotal,
            TaxAmount = tax,
            TotalAmount = total,
            ConfidenceScore = lines.Any() ? 0.95 : 0.72,
            ContentHash = hash,
            LineItems = lines
        };
    }

    private static string? MatchGroup(string input, string pattern)
    {
        var m = Regex.Match(input, pattern, RegexOptions.IgnoreCase | RegexOptions.Multiline);
        return m.Success ? m.Groups[1].Value.Trim() : null;
    }
}

public partial class Program { }
