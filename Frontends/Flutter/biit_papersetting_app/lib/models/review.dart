// Review of submitted papers: the queue, one submission, feedback.

// A paper waiting for the reviewer.
class ReviewQueueItem {
  ReviewQueueItem({
    required this.paperId,
    required this.submissionId,
    required this.paperVersionId,
    required this.revisionNumber,
    required this.courseCode,
    required this.courseTitle,
    required this.examType,
    required this.paperStatus,
    required this.setterName,
    required this.submittedAt,
  });

  final int paperId;
  final int submissionId;
  final int paperVersionId;
  final int revisionNumber;
  final String courseCode;
  final String courseTitle;
  final String examType;
  final String paperStatus;
  final String setterName;
  final DateTime submittedAt;

  factory ReviewQueueItem.fromJson(Map<String, dynamic> json) {
    return ReviewQueueItem(
      paperId: json['paperId'] as int,
      submissionId: json['submissionId'] as int,
      paperVersionId: json['paperVersionId'] as int,
      revisionNumber: json['revisionNumber'] as int,
      courseCode: json['courseCode'] as String,
      courseTitle: json['courseTitle'] as String,
      examType: json['examType'] as String,
      paperStatus: json['paperStatus'] as String,
      setterName: json['setterName'] as String,
      submittedAt: DateTime.parse(json['submittedAtUtc'] as String),
    );
  }
}

// One decision already taken on a submission.
class ReviewRecord {
  ReviewRecord({
    required this.stage,
    required this.decision,
    required this.feedback,
    required this.reviewerName,
    required this.revisionNumber,
  });

  final String stage;
  final String decision;
  final String? feedback;
  final String reviewerName;
  final int revisionNumber;

  factory ReviewRecord.fromJson(Map<String, dynamic> json) {
    return ReviewRecord(
      stage: json['stage'] as String,
      decision: json['decision'] as String,
      feedback: json['feedback'] as String?,
      reviewerName: json['reviewerName'] as String,
      revisionNumber: json['reviewedRevisionNumber'] as int,
    );
  }
}

// A submission: the revision under review and the decisions so far.
class SubmissionDetail {
  SubmissionDetail({
    required this.submissionId,
    required this.paperId,
    required this.paperStatus,
    required this.courseCode,
    required this.examType,
    required this.submittedBy,
    required this.latestReviewVersionId,
    required this.reviews,
  });

  final int submissionId;
  final int paperId;
  final String paperStatus;
  final String courseCode;
  final String examType;
  final String submittedBy;
  // The revision the reviewer sees and decides on.
  final int latestReviewVersionId;
  final List<ReviewRecord> reviews;

  factory SubmissionDetail.fromJson(Map<String, dynamic> json) {
    final List<ReviewRecord> reviews = [];
    for (final dynamic entry in json['reviews'] as List<dynamic>) {
      reviews.add(ReviewRecord.fromJson(entry as Map<String, dynamic>));
    }
    return SubmissionDetail(
      submissionId: json['submissionId'] as int,
      paperId: json['paperId'] as int,
      paperStatus: json['paperStatus'] as String,
      courseCode: json['courseCode'] as String,
      examType: json['examType'] as String,
      submittedBy: json['submittedBy'] as String,
      latestReviewVersionId: json['latestReviewVersionId'] as int,
      reviews: reviews,
    );
  }
}

// A comment on a question or on the whole paper, with its replies.
class FeedbackComment {
  FeedbackComment({
    required this.commentId,
    required this.paperItemId,
    required this.text,
    required this.authorName,
    required this.authorUserId,
    required this.createdAt,
    required this.resolvedAt,
    required this.replies,
  });

  final int commentId;
  // Null for feedback on the whole paper.
  final int? paperItemId;
  final String text;
  final String authorName;
  final int authorUserId;
  final DateTime createdAt;
  final DateTime? resolvedAt;
  final List<FeedbackComment> replies;

  bool get isResolved {
    return resolvedAt != null;
  }

  factory FeedbackComment.fromJson(Map<String, dynamic> json) {
    final List<FeedbackComment> replies = [];
    for (final dynamic entry in json['replies'] as List<dynamic>? ?? const []) {
      replies.add(FeedbackComment.fromJson(entry as Map<String, dynamic>));
    }
    DateTime? resolvedAt;
    final String? resolved = json['resolvedAtUtc'] as String?;
    if (resolved != null) {
      resolvedAt = DateTime.parse(resolved);
    }
    return FeedbackComment(
      commentId: json['commentId'] as int,
      paperItemId: json['paperItemId'] as int?,
      text: json['text'] as String,
      authorName: json['authorName'] as String,
      authorUserId: json['authorUserId'] as int,
      createdAt: DateTime.parse(json['createdAtUtc'] as String),
      resolvedAt: resolvedAt,
      replies: replies,
    );
  }
}

// "2 days ago", "just now".
String ageText(DateTime then, DateTime now) {
  final Duration age = now.difference(then);
  if (age.inDays >= 1) {
    if (age.inDays == 1) {
      return '1 day ago';
    }
    return '${age.inDays} days ago';
  }
  if (age.inHours >= 1) {
    if (age.inHours == 1) {
      return '1 hour ago';
    }
    return '${age.inHours} hours ago';
  }
  if (age.inMinutes >= 1) {
    return '${age.inMinutes} min ago';
  }
  return 'just now';
}

// One handover of the Director's authority.
class Delegation {
  Delegation({
    required this.delegationId,
    required this.delegateUserId,
    required this.delegateName,
    required this.startsAtLocal,
    required this.endsAtLocal,
    required this.status,
  });

  final int delegationId;
  final int delegateUserId;
  final String delegateName;
  // "yyyy-MM-dd HH:mm", Pakistan time.
  final String startsAtLocal;
  final String endsAtLocal;
  // ACTIVE, SCHEDULED, EXPIRED or REVOKED.
  final String status;

  factory Delegation.fromJson(Map<String, dynamic> json) {
    return Delegation(
      delegationId: json['delegationId'] as int,
      delegateUserId: json['delegateUserId'] as int,
      delegateName: json['delegateName'] as String,
      startsAtLocal: json['startsAtLocal'] as String,
      endsAtLocal: json['endsAtLocal'] as String,
      status: json['status'] as String,
    );
  }
}

// A person the Director may hand over to.
class StaffMember {
  StaffMember({
    required this.userId,
    required this.fullName,
    required this.isFaculty,
  });

  final int userId;
  final String fullName;
  // Only active faculty (Teacher or HOD) can act as Director.
  final bool isFaculty;

  factory StaffMember.fromJson(Map<String, dynamic> json) {
    bool isFaculty = false;
    for (final dynamic role in json['activeRoles'] as List<dynamic>) {
      final String code = (role as Map<String, dynamic>)['roleCode'] as String;
      if (code == 'TEACHER' || code == 'HOD') {
        isFaculty = true;
      }
    }
    return StaffMember(
      userId: json['userId'] as int,
      fullName: json['fullName'] as String,
      isFaculty: isFaculty,
    );
  }
}
