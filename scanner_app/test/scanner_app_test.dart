import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:provider/provider.dart';
import 'package:scanner_app/invoice_provider.dart';
import 'package:scanner_app/main.dart';

void main() {
  test('InvoiceProvider extracts structured line items and syncs to ERP', () {
    final provider = InvoiceProvider();
    expect(provider.invoices.length, 1);
    expect(provider.pendingSyncCount, 0);

    final extracted = provider.scanAndExtract(
      'Vendor: BuildCo\nInvoice # INV-777\nDate: 2027-04-02\nSKU-1 | Pipe | 2 | 50.00',
    );

    expect(extracted.documentNumber, 'INV-777');
    expect(extracted.subtotal, 100.00);
    expect(extracted.taxAmount, 19.00);
    expect(extracted.totalAmount, 119.00);
    expect(provider.pendingSyncCount, 1);

    final synced = provider.syncAllPendingToErp();
    expect(synced, 1);
    expect(provider.pendingSyncCount, 0);
  });

  testWidgets('ScannerDashboardScreen renders and extracts invoice on tap', (tester) async {
    await tester.pumpWidget(
      ChangeNotifierProvider(
        create: (_) => InvoiceProvider(),
        child: const InvoiceScannerApp(),
      ),
    );
    await tester.pumpAndSettle();

    expect(find.text('AI Invoice & ERP Scanner'), findsOneWidget);
    await tester.tap(find.text('Extract Structured JSON'));
    await tester.pumpAndSettle();

    expect(find.text('INV-2027-882 • Alpine Concrete & Steel'), findsOneWidget);
    expect(find.text('Sync 1 to ERP'), findsOneWidget);
  });
}
