using System;
using System.Collections.Generic;

namespace InvoiceApi.Models;

public enum DocumentType
{
    Invoice = 0,
    DeliveryNote = 1,
    Receipt = 2
}

public class ScannedDocument
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string DocumentNumber { get; set; } = string.Empty;
    public DocumentType Type { get; set; } = DocumentType.Invoice;
    public string VendorName { get; set; } = string.Empty;
    public string VendorTaxId { get; set; } = string.Empty;
    public string IssueDate { get; set; } = string.Empty;
    public string Currency { get; set; } = "EUR";
    public decimal Subtotal { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public double ConfidenceScore { get; set; }
    public string ContentHash { get; set; } = string.Empty;
    public bool ExportedToErp { get; set; } = false;
    public DateTime? ExportedAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public List<DocumentLineItem> LineItems { get; set; } = new();
}

public class DocumentLineItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ScannedDocumentId { get; set; }
    public string Sku { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal LineTotal { get; set; }
}

public record ExtractRequestDto(
    string RawOcrText,
    DocumentType Type = DocumentType.Invoice
);

public record ErpSyncRequestDto(
    List<Guid> DocumentIds,
    string TargetSystem = "Odoo"
);
