import '../models/review.dart';
import 'api_client.dart';

// Review of submitted papers by the Director or an Acting Director.
class ReviewService {
  ReviewService({required this.client});

  final ApiClient client;

  // GET /api/reviews/queue: papers waiting for this reviewer.
  Future<List<ReviewQueueItem>> queue() async {
    final List<dynamic> items = await client.getList('/api/reviews/queue');
    final List<ReviewQueueItem> queue = [];
    for (final dynamic item in items) {
      queue.add(ReviewQueueItem.fromJson(item as Map<String, dynamic>));
    }
    return queue;
  }

  Future<SubmissionDetail> submission(int submissionId) async {
    return SubmissionDetail.fromJson(
      await client.get('/api/submissions/$submissionId'),
    );
  }

  // Approves or asks for changes. Request Changes needs a reason.
  Future<void> decide(
    int submissionId,
    int versionId,
    bool approve,
    String feedback,
  ) async {
    String decision = 'CHANGES_REQUESTED';
    if (approve) {
      decision = 'APPROVED';
    }
    await client.post(
      '/api/submissions/$submissionId/reviews',
      body: {
        'stage': 'DIRECTOR',
        'decision': decision,
        'feedback': feedback,
        'reviewedVersionId': versionId,
      },
    );
  }

  // A Director edit makes a new revision. Returns its version id.
  Future<int> editQuestion(
    int submissionId,
    int versionId,
    int paperItemId,
    Map<String, dynamic> question,
    String reason,
  ) async {
    final Map<String, dynamic> body = Map<String, dynamic>.of(question);
    body['editReason'] = reason;
    final Map<String, dynamic> json = await client.put(
      '/api/submissions/$submissionId/versions/$versionId/questions/'
      '$paperItemId',
      body,
    );
    return json['paperVersionId'] as int;
  }

  // Records that this reviewer opened the question on this revision.
  Future<void> markViewed(int versionId, int paperItemId) async {
    await client.post(
      '/api/paper-versions/$versionId/items/$paperItemId/viewed',
      body: {},
    );
  }

  // POST /api/papers/{paperId}/reminders: reminds the paper's setter.
  Future<void> remind(int paperId) async {
    await client.post('/api/papers/$paperId/reminders', body: {});
  }

  Future<List<FeedbackComment>> comments(int versionId) async {
    final List<dynamic> items = await client.getList(
      '/api/paper-versions/$versionId/comments',
    );
    final List<FeedbackComment> comments = [];
    for (final dynamic item in items) {
      comments.add(FeedbackComment.fromJson(item as Map<String, dynamic>));
    }
    return comments;
  }

  Future<void> addComment(int versionId, int paperItemId, String text) async {
    await client.post(
      '/api/paper-versions/$versionId/comments',
      body: {'text': text, 'paperItemId': paperItemId},
    );
  }

  Future<void> resolve(int versionId, int commentId) async {
    await client.post(
      '/api/paper-versions/$versionId/comments/$commentId/resolve',
      body: {},
    );
  }
}
