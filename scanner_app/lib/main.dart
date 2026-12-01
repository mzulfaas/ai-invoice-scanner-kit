import 'package:flutter/material.dart';
import 'package:provider/provider.dart';
import 'invoice_provider.dart';

void main() {
  runApp(
    ChangeNotifierProvider(
      create: (_) => InvoiceProvider(),
      child: const InvoiceScannerApp(),
    ),
  );
}

class InvoiceScannerApp extends StatelessWidget {
  const InvoiceScannerApp({super.key});

  @override
  Widget build(BuildContext context) {
    return MaterialApp(
      title: 'AI Invoice & ERP Scanner',
      debugShowCheckedModeBanner: false,
      theme: ThemeData(
        useMaterial3: true,
        colorScheme: ColorScheme.fromSeed(seedColor: const Color(0xFF00B894), brightness: Brightness.dark),
        scaffoldBackgroundColor: const Color(0xFF0D1117),
        cardTheme: CardThemeData(
          color: const Color(0xFF161B22),
          elevation: 0,
          shape: RoundedRectangleBorder(
            borderRadius: BorderRadius.circular(14),
            side: BorderSide(color: Colors.white.withOpacity(0.08)),
          ),
        ),
      ),
      home: const ScannerDashboardScreen(),
    );
  }
}

class ScannerDashboardScreen extends StatefulWidget {
  const ScannerDashboardScreen({super.key});

  @override
  State<ScannerDashboardScreen> createState() => _ScannerDashboardScreenState();
}

class _ScannerDashboardScreenState extends State<ScannerDashboardScreen> {
  final _ocrController = TextEditingController(
    text: 'Vendor: Alpine Concrete & Steel\nInvoice # INV-2027-882\nDate: 2027-04-02\nCEM-25 | Portland Cement 25kg | 20 | 8.50\nSTL-BAR | Rebar Steel 12mm | 10 | 24.00',
  );

  @override
  Widget build(BuildContext context) {
    final provider = context.watch<InvoiceProvider>();

    return Scaffold(
      appBar: AppBar(
        backgroundColor: Colors.transparent,
        title: const Text('AI Invoice & ERP Scanner', style: TextStyle(fontWeight: FontWeight.bold)),
        actions: [
          if (provider.pendingSyncCount > 0)
            Padding(
              padding: const EdgeInsets.only(right: 12),
              child: FilledButton.icon(
                icon: const Icon(Icons.cloud_upload_outlined, size: 18),
                label: Text('Sync ${provider.pendingSyncCount} to ERP'),
                onPressed: () {
                  final synced = provider.syncAllPendingToErp();
                  ScaffoldMessenger.of(context).showSnackBar(
                    SnackBar(content: Text('Synced $synced documents to ERP ledger.')),
                  );
                },
              ),
            ),
        ],
      ),
      body: ListView(
        padding: const EdgeInsets.all(16),
        children: [
          Row(
            children: [
              Expanded(child: _kpiCard('Processed Value', '€${provider.totalProcessedValue.toStringAsFixed(2)}', const Color(0xFF00B894))),
              const SizedBox(width: 12),
              Expanded(child: _kpiCard('Pending ERP Sync', '${provider.pendingSyncCount}', const Color(0xFFFDCB6E))),
            ],
          ),
          const SizedBox(height: 16),
          Card(
            child: Padding(
              padding: const EdgeInsets.all(16),
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  const Text('Field Capture / OCR Extraction Simulator', style: TextStyle(fontWeight: FontWeight.bold, fontSize: 15)),
                  const SizedBox(height: 10),
                  TextField(
                    controller: _ocrController,
                    maxLines: 5,
                    style: const TextStyle(fontFamily: 'monospace', fontSize: 12),
                    decoration: const InputDecoration(border: OutlineInputBorder()),
                  ),
                  const SizedBox(height: 12),
                  SizedBox(
                    width: double.infinity,
                    child: FilledButton.icon(
                      icon: const Icon(Icons.document_scanner),
                      label: const Text('Extract Structured JSON'),
                      onPressed: () {
                        if (_ocrController.text.trim().isNotEmpty) {
                          provider.scanAndExtract(_ocrController.text);
                        }
                      },
                    ),
                  ),
                ],
              ),
            ),
          ),
          const SizedBox(height: 16),
          const Text('Extracted Documents', style: TextStyle(fontWeight: FontWeight.bold, fontSize: 16)),
          const SizedBox(height: 8),
          ...provider.invoices.map(
            (inv) => Card(
              margin: const EdgeInsets.only(bottom: 10),
              child: ListTile(
                leading: CircleAvatar(
                  backgroundColor: inv.exportedToErp ? const Color(0xFF00B894).withOpacity(0.2) : const Color(0xFFFDCB6E).withOpacity(0.2),
                  child: Icon(inv.exportedToErp ? Icons.check : Icons.pending_actions, color: inv.exportedToErp ? const Color(0xFF00B894) : const Color(0xFFFDCB6E)),
                ),
                title: Text('${inv.documentNumber} • ${inv.vendorName}', style: const TextStyle(fontWeight: FontWeight.bold)),
                subtitle: Text('${inv.lineItems.length} line items • Confidence ${(inv.confidenceScore * 100).toInt()}%'),
                trailing: Column(
                  mainAxisAlignment: MainAxisAlignment.center,
                  crossAxisAlignment: CrossAxisAlignment.end,
                  children: [
                    Text('€${inv.totalAmount.toStringAsFixed(2)}', style: const TextStyle(fontWeight: FontWeight.w900, color: Color(0xFF00B894))),
                    Text(inv.exportedToErp ? 'SYNCED' : 'PENDING', style: const TextStyle(fontSize: 10, color: Colors.white54)),
                  ],
                ),
              ),
            ),
          ),
        ],
      ),
    );
  }

  Widget _kpiCard(String label, String val, Color color) {
    return Card(
      child: Padding(
        padding: const EdgeInsets.all(16),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Text(label, style: const TextStyle(color: Colors.white60, fontSize: 12)),
            const SizedBox(height: 6),
            Text(val, style: TextStyle(fontWeight: FontWeight.w900, fontSize: 20, color: color)),
          ],
        ),
      ),
    );
  }
}
