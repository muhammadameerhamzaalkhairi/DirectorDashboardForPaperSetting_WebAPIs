// An approved paper on the Data Cell home: still waiting for its sealed packet,
// or already received.
class HandoverPaper {
  HandoverPaper({
    required this.paperId,
    required this.courseCode,
    required this.received,
    required this.examType,
    this.courseTitle,
    this.personName,
    this.setterUserId,
  });

  final int paperId;
  final String courseCode;
  // True once Data Cell has recorded the sealed packet.
  final bool received;
  final String examType;
  // The list of received papers has no course title.
  final String? courseTitle;
  // The setter while waiting, the person who delivered after receipt.
  final String? personName;
  // The setter, who delivers the packet unless someone else is named.
  final int? setterUserId;

  // One item of GET /api/datacell/receipts/pending.
  factory HandoverPaper.fromPendingJson(Map<String, dynamic> json) {
    return HandoverPaper(
      paperId: json['paperId'] as int,
      courseCode: json['courseCode'] as String,
      received: false,
      examType: json['examType'] as String,
      courseTitle: json['courseTitle'] as String?,
      personName: json['setterName'] as String?,
      setterUserId: json['setterUserId'] as int?,
    );
  }

  // One item of GET /api/datacell/receipts.
  factory HandoverPaper.fromReceivedJson(Map<String, dynamic> json) {
    String? deliveredBy;
    final dynamic receipt = json['receipt'];
    if (receipt is Map<String, dynamic>) {
      deliveredBy = receipt['deliveredBy'] as String?;
    }
    return HandoverPaper(
      paperId: json['paperId'] as int,
      courseCode: json['courseCode'] as String,
      received: true,
      examType: json['examType'] as String,
      personName: deliveredBy,
    );
  }
}
