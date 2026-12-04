import '../models/submission.dart';
import 'api_client.dart';
import 'api_config.dart';

// The pre-submit checklist and the submission to the Director.
class SubmissionService {
  SubmissionService({required this.client});

  final ApiClient client;

  Future<Checklist> checklist(int versionId) async {
    return Checklist.fromJson(
      await client.get('/api/paper-versions/$versionId/submission-checklist'),
    );
  }

  Future<SubmissionResult> submit(int versionId, String rowVersion) async {
    return SubmissionResult.fromJson(
      await client.post(
        '/api/paper-versions/$versionId/submit',
        body: {'expectedRowVersion': rowVersion},
        timeout: ApiConfig.longTimeout,
      ),
    );
  }
}
