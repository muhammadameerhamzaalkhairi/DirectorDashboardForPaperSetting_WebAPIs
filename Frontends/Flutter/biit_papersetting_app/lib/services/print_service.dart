import 'dart:typed_data';

import '../models/print_export.dart';
import 'api_client.dart';

// The approved-paper PDF and the Data Cell receipt.
class PrintService {
  PrintService({required this.client});

  final ApiClient client;

  // GET /api/papers/{paperId}/approved-pdf: earlier exports, newest last.
  Future<List<PrintExport>> exports(int paperId) async {
    final List<dynamic> items = await client.getList(
      '/api/papers/$paperId/approved-pdf',
    );
    final List<PrintExport> exports = [];
    for (final dynamic item in items) {
      exports.add(PrintExport.fromJson(item as Map<String, dynamic>));
    }
    return exports;
  }

  // POST /api/papers/{paperId}/approved-pdf: builds the PDF of the approved
  // revision and stores it.
  Future<PrintExport> generate(int paperId) async {
    final Map<String, dynamic> json = await client.post(
      '/api/papers/$paperId/approved-pdf',
    );
    return PrintExport.fromJson(json);
  }

  // GET /api/print-exports/{exportId}/file: the PDF bytes.
  Future<Uint8List> download(int exportId) {
    return client.getBytes('/api/print-exports/$exportId/file');
  }

  // The PDF of the paper: the latest stored export, or a new one when the
  // paper has none yet.
  Future<PrintExport> latestOrGenerate(int paperId) async {
    final List<PrintExport> all = await exports(paperId);
    PrintExport? latest;
    for (final PrintExport export in all) {
      if (latest == null || export.exportId > latest.exportId) {
        latest = export;
      }
    }
    if (latest != null) {
      return latest;
    }
    return generate(paperId);
  }

  // POST /api/datacell/receipts: records that the sealed packet arrived.
  Future<ReceiptRecord> recordReceipt(
    int paperId, {
    int? deliveredByUserId,
    String? remarks,
  }) async {
    final Map<String, dynamic> body = {'paperId': paperId};
    if (deliveredByUserId != null) {
      body['deliveredByUserId'] = deliveredByUserId;
    }
    if (remarks != null && remarks.isNotEmpty) {
      body['remarks'] = remarks;
    }
    final Map<String, dynamic> json = await client.post(
      '/api/datacell/receipts',
      body: body,
    );
    return ReceiptRecord.fromJson(json['receipt'] as Map<String, dynamic>);
  }
}
