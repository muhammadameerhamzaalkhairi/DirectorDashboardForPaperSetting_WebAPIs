import 'workspace.dart';

// Past approved papers of a course that the draft may reuse.
class ArchiveSource {
  ArchiveSource({
    required this.sourceVersionId,
    required this.courseCode,
    required this.sessionName,
    required this.examType,
    required this.questionCount,
    required this.marks,
  });

  final int sourceVersionId;
  final String courseCode;
  final String sessionName;
  final String examType;
  final int questionCount;
  final double marks;

  // "Spring 2026 · Mid".
  String get label {
    return '$sessionName · $examType';
  }

  factory ArchiveSource.fromJson(Map<String, dynamic> json) {
    return ArchiveSource(
      sourceVersionId: json['sourceVersionId'] as int,
      courseCode: json['courseCode'] as String,
      sessionName: json['sessionName'] as String,
      examType: json['examType'] as String,
      questionCount: json['questionCount'] as int,
      marks: (json['marks'] as num).toDouble(),
    );
  }
}

// One question of a past paper, already matched to the current exam where
// possible. Topics and CLOs outside the exam arrive empty, with an issue.
class ArchiveQuestion {
  ArchiveQuestion({
    required this.sourceItemId,
    required this.number,
    required this.imageCount,
    required this.issues,
    required this.item,
  });

  final int sourceItemId;
  final int number;
  final int imageCount;
  final List<String> issues;
  // The same shape as a workspace question, so it can be shown and edited.
  final WorkspaceItem item;

  factory ArchiveQuestion.fromJson(Map<String, dynamic> json) {
    final List<QuestionPart> parts = [];
    for (final dynamic part in json['parts'] as List<dynamic>) {
      parts.add(QuestionPart.fromJson(part as Map<String, dynamic>));
    }
    final List<CloMapping> mappings = [];
    for (final dynamic entry in json['cloMappings'] as List<dynamic>) {
      final Map<String, dynamic> mapping = entry as Map<String, dynamic>;
      final int? examCloId = mapping['examCloId'] as int?;
      if (examCloId != null) {
        mappings.add(
          CloMapping(
            examCloId: examCloId,
            code: mapping['sourceCloCode'] as String,
            partKey: mapping['partKey'] as int?,
          ),
        );
      }
    }
    final List<String> issues = [];
    for (final dynamic issue in json['issues'] as List<dynamic>) {
      issues.add(issue as String);
    }
    final int sourceItemId = json['sourceItemId'] as int;
    final int number = json['sourceQuestionNumber'] as int;
    return ArchiveQuestion(
      sourceItemId: sourceItemId,
      number: number,
      imageCount: json['imageCount'] as int,
      issues: issues,
      item: WorkspaceItem(
        paperItemId: sourceItemId,
        placement: 'MAIN',
        sortOrder: number,
        questionVersionId: 0,
        prompt: json['prompt'] as String,
        difficulty: json['difficulty'] as String,
        authorName: '',
        marks: (json['marks'] as num).toDouble(),
        canEdit: false,
        parts: parts,
        cloMappings: mappings,
        attachments: const [],
      ),
    );
  }
}

// One past paper with its questions.
class ArchivePaper {
  ArchivePaper({
    required this.source,
    required this.questions,
    this.instructions,
  });

  final ArchiveSource source;
  final String? instructions;
  final List<ArchiveQuestion> questions;

  factory ArchivePaper.fromJson(Map<String, dynamic> json) {
    final List<ArchiveQuestion> questions = [];
    for (final dynamic question in json['questions'] as List<dynamic>) {
      questions.add(ArchiveQuestion.fromJson(question as Map<String, dynamic>));
    }
    return ArchivePaper(
      source: ArchiveSource.fromJson(json['source'] as Map<String, dynamic>),
      instructions: json['sourceInstructions'] as String?,
      questions: questions,
    );
  }
}
