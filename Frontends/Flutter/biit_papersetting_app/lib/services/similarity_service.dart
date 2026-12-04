import '../models/similarity.dart';
import 'api_client.dart';
import 'api_config.dart';

// Similarity of a draft to approved past papers.
class SimilarityService {
  SimilarityService({required this.client});

  final ApiClient client;

  // "EXACT" answers finished. "SEMANTIC" answers "PENDING": read the run again
  // until it is finished.
  Future<SimilarityReport> start(int versionId, String mode) async {
    return SimilarityReport.fromJson(
      await client.post(
        '/api/paper-versions/$versionId/similarity',
        body: {'mode': mode},
        timeout: ApiConfig.longTimeout,
      ),
    );
  }

  Future<SimilarityReport> report(int runId) async {
    return SimilarityReport.fromJson(
      await client.get('/api/similarity-runs/$runId'),
    );
  }

  // The newest finished check that still fits the draft, or null.
  Future<SimilarityReport?> latest(int versionId) async {
    for (final dynamic entry in await client.getList(
      '/api/paper-versions/$versionId/similarity',
    )) {
      final Map<String, dynamic> run = entry as Map<String, dynamic>;
      if (run['status'] == 'COMPLETED' && run['isStale'] == false) {
        return report(run['runId'] as int);
      }
    }
    return null;
  }
}
