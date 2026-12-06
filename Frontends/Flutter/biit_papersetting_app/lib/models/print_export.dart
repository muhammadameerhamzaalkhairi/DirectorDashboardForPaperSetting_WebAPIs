// One generated PDF of an approved revision (PrintExportResponse).
class PrintExport {
  PrintExport({
    required this.exportId,
    required this.revisionNumber,
    required this.fileName,
    required this.generatedAtUtc,
  });

  final int exportId;
  final int revisionNumber;
  final String fileName;
  final String generatedAtUtc;

  factory PrintExport.fromJson(Map<String, dynamic> json) {
    return PrintExport(
      exportId: json['printExportId'] as int,
      revisionNumber: json['revisionNumber'] as int,
      fileName: json['fileName'] as String,
      generatedAtUtc: json['generatedAtUtc'] as String,
    );
  }
}

// The sealed-packet receipt of a paper (ReceiptInfo).
class ReceiptRecord {
  ReceiptRecord({
    required this.receivedBy,
    required this.deliveredBy,
    required this.receivedAtUtc,
    this.remarks,
  });

  final String receivedBy;
  final String deliveredBy;
  final String receivedAtUtc;
  final String? remarks;

  factory ReceiptRecord.fromJson(Map<String, dynamic> json) {
    return ReceiptRecord(
      receivedBy: json['receivedBy'] as String,
      deliveredBy: json['deliveredBy'] as String,
      receivedAtUtc: json['receivedAtUtc'] as String,
      remarks: json['remarks'] as String?,
    );
  }
}
