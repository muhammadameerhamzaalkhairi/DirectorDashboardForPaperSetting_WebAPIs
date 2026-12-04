import '../models/archive.dart';
import 'api_client.dart';

// Reuse of approved past papers of the same course.
class ArchiveService {
  ArchiveService({required this.client});

  final ApiClient client;

  Future<List<ArchiveSource>> sources(int versionId) async {
    final List<ArchiveSource> list = [];
    for (final dynamic source in await client.getList(
      '/api/paper-versions/$versionId/archive',
    )) {
      list.add(ArchiveSource.fromJson(source as Map<String, dynamic>));
    }
    return list;
  }

  // The questions of one past paper, matched to the current exam.
  Future<ArchivePaper> paper(int versionId, int sourceVersionId) async {
    return ArchivePaper.fromJson(
      await client.get(
        '/api/paper-versions/$versionId/archive/$sourceVersionId/preview',
      ),
    );
  }

  // Problems of the edited selection, as "Source question N: text". Nothing is
  // saved; an empty list means it can be pasted.
  Future<List<String>> check(
    int versionId,
    int sourceVersionId,
    List<Map<String, dynamic>> questions,
  ) async {
    final Map<String, dynamic> json = await client.post(
      '/api/paper-versions/$versionId/archive/$sourceVersionId/paste/check',
      body: {'questions': questions},
    );
    final List<String> problems = [];
    final Map<String, dynamic> found =
        json['problems'] as Map<String, dynamic>? ?? {};
    for (final String question in found.keys) {
      for (final dynamic text in found[question] as List<dynamic>) {
        problems.add('$question: $text');
      }
    }
    return problems;
  }

  // Adds the edited questions to the end of the Full Paper (setter only).
  Future<void> paste(
    int versionId,
    int sourceVersionId,
    List<Map<String, dynamic>> questions,
    String rowVersion, {
    bool includeInstructions = false,
  }) async {
    await client.post(
      '/api/paper-versions/$versionId/archive/$sourceVersionId/paste',
      body: {
        'expectedRowVersion': rowVersion,
        'includeInstructions': includeInstructions,
        'questions': questions,
      },
    );
  }
}
