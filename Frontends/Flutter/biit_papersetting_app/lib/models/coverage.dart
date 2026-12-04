// Topic coverage of one course exam.

// One topic of the course outline. A topic with a parent is a subtopic.
class OutlineTopic {
  OutlineTopic({
    required this.topicId,
    required this.title,
    this.parentId,
    this.week,
  });

  final int topicId;
  final String title;
  final int? parentId;
  final int? week;

  static List<OutlineTopic> list(dynamic json) {
    final List<OutlineTopic> topics = [];
    for (final dynamic item in json as List<dynamic>) {
      final Map<String, dynamic> map = item as Map<String, dynamic>;
      topics.add(
        OutlineTopic(
          topicId: map['topicId'] as int,
          title: map['topicTitle'] as String,
          parentId: map['parentTopicId'] as int?,
          week: map['weekNumber'] as int?,
        ),
      );
    }
    return topics;
  }
}

// What the signed-in teacher recorded for one of their own sections.
class SectionCoverage {
  SectionCoverage({
    required this.teachingAssignmentId,
    required this.sectionName,
    required this.submitted,
    required this.statuses,
  });

  final int teachingAssignmentId;
  final String sectionName;
  final bool submitted;
  // "COVERED", "IN_PROGRESS" or "NOT_STARTED" by topic id.
  final Map<int, String> statuses;

  factory SectionCoverage.fromJson(Map<String, dynamic> json) {
    final Map<int, String> statuses = {};
    for (final dynamic item in json['topics'] as List<dynamic>) {
      final Map<String, dynamic> map = item as Map<String, dynamic>;
      statuses[map['topicId'] as int] = map['status'] as String;
    }
    return SectionCoverage(
      teachingAssignmentId: json['teachingAssignmentId'] as int,
      sectionName: json['sectionName'] as String,
      submitted: json['submissionStatus'] == 'SUBMITTED',
      statuses: statuses,
    );
  }
}

// The outline and the teacher's own sections (TeacherCoverageResponse).
class TeacherCoverage {
  TeacherCoverage({
    required this.scopeLocked,
    required this.topics,
    required this.sections,
  });

  // True once drafting started: coverage can no longer change.
  final bool scopeLocked;
  final List<OutlineTopic> topics;
  final List<SectionCoverage> sections;

  factory TeacherCoverage.fromJson(Map<String, dynamic> json) {
    final List<SectionCoverage> sections = [];
    for (final dynamic item in json['mySections'] as List<dynamic>) {
      sections.add(SectionCoverage.fromJson(item as Map<String, dynamic>));
    }
    return TeacherCoverage(
      scopeLocked: json['scopeLocked'] as bool,
      topics: OutlineTopic.list(json['topics']),
      sections: sections,
    );
  }
}

// One section of the course in the coverage matrix.
class MatrixSection {
  MatrixSection({
    required this.teachingAssignmentId,
    required this.sectionName,
    required this.teacherUserId,
    required this.teacherName,
    required this.submitted,
  });

  final int teachingAssignmentId;
  final String sectionName;
  final int teacherUserId;
  final String teacherName;
  final bool submitted;
}

// One topic across all sections.
class MatrixTopic {
  MatrixTopic({
    required this.topicId,
    required this.title,
    required this.statusBySection,
    this.parentId,
  });

  final int topicId;
  final String title;
  final int? parentId;
  // Status by teaching assignment id.
  final Map<int, String> statusBySection;
}

// Coverage of every section, the common topics and what blocks drafting
// (CoverageMatrixResponse).
class CoverageMatrix {
  CoverageMatrix({
    required this.sections,
    required this.topics,
    required this.commonTopics,
    required this.scopeLocked,
    required this.canStartDrafting,
    required this.blockers,
  });

  final List<MatrixSection> sections;
  final List<MatrixTopic> topics;
  final List<OutlineTopic> commonTopics;
  final bool scopeLocked;
  final bool canStartDrafting;
  // The server's reasons why drafting cannot start yet.
  final List<String> blockers;

  factory CoverageMatrix.fromJson(Map<String, dynamic> json) {
    final List<MatrixSection> sections = [];
    for (final dynamic item in json['sections'] as List<dynamic>) {
      final Map<String, dynamic> map = item as Map<String, dynamic>;
      sections.add(
        MatrixSection(
          teachingAssignmentId: map['teachingAssignmentId'] as int,
          sectionName: map['sectionName'] as String,
          teacherUserId: map['teacherUserId'] as int,
          teacherName: map['teacherName'] as String,
          submitted: map['submissionStatus'] == 'SUBMITTED',
        ),
      );
    }
    final List<MatrixTopic> topics = [];
    for (final dynamic item in json['topics'] as List<dynamic>) {
      final Map<String, dynamic> map = item as Map<String, dynamic>;
      final Map<int, String> statuses = {};
      final Map<String, dynamic> raw =
          map['statusBySection'] as Map<String, dynamic>;
      for (final MapEntry<String, dynamic> entry in raw.entries) {
        statuses[int.parse(entry.key)] = entry.value as String;
      }
      topics.add(
        MatrixTopic(
          topicId: map['topicId'] as int,
          title: map['topicTitle'] as String,
          parentId: map['parentTopicId'] as int?,
          statusBySection: statuses,
        ),
      );
    }
    final Map<String, dynamic> readiness =
        json['readiness'] as Map<String, dynamic>;
    final List<String> blockers = [];
    for (final dynamic reason in readiness['reasons'] as List<dynamic>) {
      blockers.add(reason as String);
    }
    return CoverageMatrix(
      sections: sections,
      topics: topics,
      commonTopics: OutlineTopic.list(json['commonTopics']),
      scopeLocked: json['scopeLocked'] as bool,
      canStartDrafting: readiness['canStartDrafting'] as bool,
      blockers: blockers,
    );
  }
}
