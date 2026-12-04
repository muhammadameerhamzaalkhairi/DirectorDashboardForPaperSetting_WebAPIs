// What publishing the academic workbook did (PublishResultResponse).
class PublishResult {
  PublishResult({
    required this.importBatchId,
    required this.recordsAdded,
    required this.alreadyPublished,
    required this.roleRequestCount,
  });

  final int importBatchId;
  // Counted by the database, including course outlines it created.
  final int recordsAdded;
  // True when this repeats an earlier publish of the same preview.
  final bool alreadyPublished;
  // Roles such as HOD that only the Director can grant.
  final int roleRequestCount;

  factory PublishResult.fromJson(Map<String, dynamic> json) {
    final List<dynamic> requests = json['roleRequests'] as List<dynamic>;
    return PublishResult(
      importBatchId: json['importBatchId'] as int,
      recordsAdded: json['recordsAdded'] as int,
      alreadyPublished: json['alreadyPublished'] as bool,
      roleRequestCount: requests.length,
    );
  }
}
