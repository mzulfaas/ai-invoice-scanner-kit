import 'package:flutter/foundation.dart';

class LineItem {
  final String sku;
  final String description;
  final int quantity;
  final double unitPrice;

  const LineItem({
    required this.sku,
    required this.description,
    required this.quantity,
    required this.unitPrice,
  });

  double get lineTotal => double.parse((quantity * unitPrice).toStringAsFixed(2));
}

class ScannedInvoice {
  final String id;
  final String documentNumber;
  final String vendorName;
  final String issueDate;
  final String currency;
  final double subtotal;
  final double taxAmount;
  final double totalAmount;
  final double confidenceScore;
  final List<LineItem> lineItems;
  bool exportedToErp;

  ScannedInvoice({
    required this.id,
    required this.documentNumber,
    required this.vendorName,
    required this.issueDate,
    this.currency = 'EUR',
    required this.subtotal,
    required this.taxAmount,
    required this.totalAmount,
    required this.confidenceScore,
    required this.lineItems,
    this.exportedToErp = false,
  });
}

class InvoiceProvider extends ChangeNotifier {
  final List<ScannedInvoice> _invoices = [
    ScannedInvoice(
      id: 'doc-1',
      documentNumber: 'INV-2027-0419',
      vendorName: 'Nordic Timber & Logistics GmbH',
      issueDate: '2027-03-14',
      subtotal: 1240.00,
      taxAmount: 235.60,
      totalAmount: 1475.60,
      confidenceScore: 0.96,
      exportedToErp: true,
      lineItems: const [
        LineItem(sku: 'PAL-EU-01', description: 'Euro-Pallet Grade A', quantity: 40, unitPrice: 18.50),
        LineItem(sku: 'STR-HD-50', description: 'Steel Strapping Roll', quantity: 10, unitPrice: 50.00),
      ],
    ),
  ];

  List<ScannedInvoice> get invoices => List.unmodifiable(_invoices);

  int get pendingSyncCount => _invoices.where((i) => !i.exportedToErp).length;
  double get totalProcessedValue =>
      double.parse(_invoices.fold(0.0, (s, i) => s + i.totalAmount).toStringAsFixed(2));

  ScannedInvoice scanAndExtract(String rawOcrText) {
    final docNumMatch = RegExp(r'(?:Invoice|Delivery Note|Doc)\s*(?:#|No\.?:?)\s*([A-Z0-9\-]+)', caseSensitive: false).firstMatch(rawOcrText);
    final vendorMatch = RegExp(r'(?:Vendor|From|Supplier):\s*(.+)', caseSensitive: false).firstMatch(rawOcrText);
    final dateMatch = RegExp(r'Date:\s*(\d{4}-\d{2}-\d{2})', caseSensitive: false).firstMatch(rawOcrText);

    final lines = <LineItem>[];
    final lineRegex = RegExp(r'^([A-Z0-9\-]+)\s*\|\s*(.+?)\s*\|\s*(\d+)\s*\|\s*([\d\.]+)$', multiLine: true);
    for (final m in lineRegex.allMatches(rawOcrText)) {
      lines.add(LineItem(
        sku: m.group(1)!.trim(),
        description: m.group(2)!.trim(),
        quantity: int.parse(m.group(3)!),
        unitPrice: double.parse(m.group(4)!),
      ));
    }

    final subtotal = double.parse(lines.fold(0.0, (s, l) => s + l.lineTotal).toStringAsFixed(2));
    final tax = double.parse((subtotal * 0.19).toStringAsFixed(2));
    final total = double.parse((subtotal + tax).toStringAsFixed(2));

    final doc = ScannedInvoice(
      id: 'doc-${_invoices.length + 1}',
      documentNumber: docNumMatch?.group(1)?.trim() ?? 'INV-NEW-${_invoices.length + 1}',
      vendorName: vendorMatch?.group(1)?.trim() ?? 'Field Supplier',
      issueDate: dateMatch?.group(1)?.trim() ?? '2027-04-02',
      subtotal: subtotal,
      taxAmount: tax,
      totalAmount: total,
      confidenceScore: lines.isNotEmpty ? 0.95 : 0.72,
      lineItems: lines,
      exportedToErp: false,
    );

    _invoices.insert(0, doc);
    notifyListeners();
    return doc;
  }

  int syncAllPendingToErp() {
    int count = 0;
    for (final inv in _invoices) {
      if (!inv.exportedToErp) {
        inv.exportedToErp = true;
        count++;
      }
    }
    if (count > 0) notifyListeners();
    return count;
  }
}
