import 'coverage.dart';

// A confirmed CLO of the exam; questions claim it by its examCloId.
class WorkspaceClo {
  WorkspaceClo({
    required this.examCloId,
    required this.code,
    required this.statement,
  });

  final int examCloId;
  final String code;
  final String statement;
}

// One part of a saved question. A "GROUP" holds sub-parts; an "ITEM" carries
// marks, a topic and a difficulty.
class QuestionPart {
  QuestionPart({
    required this.key,
    required this.kind,
    required this.label,
    required this.text,
    this.parentKey,
    this.topicId,
    this.marks,
    this.difficulty,
  });

  final int key;
  final int? parentKey;
  final String kind;
  final String label;
  final String text;
  final int? topicId;
  final double? marks;
  // "EASY", "MEDIUM" or "HARD".
  final String? difficulty;

  factory QuestionPart.fromJson(Map<String, dynamic> json) {
    final num? marks = json['marks'] as num?;
    return QuestionPart(
      key: json['key'] as int,
      parentKey: json['parentKey'] as int?,
      kind: json['kind'] as String,
      label: json['label'] as String,
      text: json['text'] as String,
      topicId: json['topicId'] as int?,
      marks: marks?.toDouble(),
      difficulty: json['difficulty'] as String?,
    );
  }
}

// A CLO claimed by the whole question (partKey null) or by one part.
class CloMapping {
  CloMapping({required this.examCloId, required this.code, this.partKey});

  final int examCloId;
  final String code;
  final int? partKey;

  factory CloMapping.fromJson(Map<String, dynamic> json) {
    return CloMapping(
      examCloId: json['examCloId'] as int,
      code: json['cloCode'] as String,
      partKey: json['partKey'] as int?,
    );
  }
}

class QuestionAttachment {
  QuestionAttachment({
    required this.attachmentId,
    required this.displayOrder,
    required this.fileName,
    required this.url,
    this.partKey,
  });

  final int attachmentId;
  final int displayOrder;
  final String fileName;
  // Needs the session header, so it is downloaded through ApiClient.
  final String url;
  final int? partKey;

  factory QuestionAttachment.fromJson(Map<String, dynamic> json) {
    return QuestionAttachment(
      attachmentId: json['attachmentId'] as int,
      displayOrder: json['displayOrder'] as int,
      fileName: json['fileName'] as String,
      url: json['url'] as String,
      partKey: json['partKey'] as int?,
    );
  }
}

// A Full Paper position the setter gave to another teacher, not written yet.
class QuestionAssignment {
  QuestionAssignment({
    required this.assignmentId,
    required this.sortOrder,
    required this.teacherUserId,
    required this.teacherName,
    required this.isMine,
  });

  final int assignmentId;
  final int sortOrder;
  final int teacherUserId;
  final String teacherName;
  // The signed-in teacher is the one asked to write it.
  final bool isMine;

  factory QuestionAssignment.fromJson(Map<String, dynamic> json) {
    return QuestionAssignment(
      assignmentId: json['questionAssignmentId'] as int,
      sortOrder: json['sortOrder'] as int,
      teacherUserId: json['teacherUserId'] as int,
      teacherName: json['teacherName'] as String,
      isMine: json['isMine'] as bool,
    );
  }
}

// Another teacher of the course who can be asked to write a question.
class AssignableTeacher {
  AssignableTeacher({required this.userId, required this.fullName});

  final int userId;
  final String fullName;
}

// One numbered place in a tab: a written question or one still assigned.
class PaperPosition {
  PaperPosition({this.item, this.assignment});

  final WorkspaceItem? item;
  final QuestionAssignment? assignment;
}

// A question in the draft, in the paper ("MAIN") or beside it ("EXTRA").
class WorkspaceItem {
  WorkspaceItem({
    required this.paperItemId,
    required this.placement,
    this.sortOrder = 0,
    required this.questionVersionId,
    required this.prompt,
    required this.difficulty,
    required this.authorName,
    required this.marks,
    required this.canEdit,
    required this.parts,
    required this.cloMappings,
    required this.attachments,
  });

  final int paperItemId;
  final String placement;
  // The position inside its tab.
  final int sortOrder;
  final int questionVersionId;
  final String prompt;
  final String difficulty;
  final String authorName;
  final double marks;
  final bool canEdit;
  final List<QuestionPart> parts;
  final List<CloMapping> cloMappings;
  final List<QuestionAttachment> attachments;

  // A question without parts is stored as a single scored part labelled "Q".
  bool get isSimple {
    return parts.length == 1 &&
        parts.first.kind == 'ITEM' &&
        parts.first.label == 'Q';
  }

  // The question text. Older single parts may add a second line.
  String get fullText {
    if (isSimple && parts.first.text.trim() != prompt.trim()) {
      return '$prompt\n${parts.first.text}';
    }
    return prompt;
  }

  factory WorkspaceItem.fromJson(Map<String, dynamic> json) {
    final List<QuestionPart> parts = [];
    for (final dynamic part in json['parts'] as List<dynamic>) {
      parts.add(QuestionPart.fromJson(part as Map<String, dynamic>));
    }
    final List<CloMapping> mappings = [];
    for (final dynamic mapping in json['cloMappings'] as List<dynamic>) {
      mappings.add(CloMapping.fromJson(mapping as Map<String, dynamic>));
    }
    final List<QuestionAttachment> attachments = [];
    for (final dynamic file in json['attachments'] as List<dynamic>) {
      attachments.add(
        QuestionAttachment.fromJson(file as Map<String, dynamic>),
      );
    }
    return WorkspaceItem(
      paperItemId: json['paperItemId'] as int,
      placement: json['placement'] as String,
      sortOrder: json['sortOrder'] as int,
      questionVersionId: json['questionVersionId'] as int,
      prompt: json['prompt'] as String,
      difficulty: json['difficulty'] as String,
      authorName: json['authorName'] as String,
      marks: (json['marks'] as num).toDouble(),
      canEdit: json['canEdit'] as bool,
      parts: parts,
      cloMappings: mappings,
      attachments: attachments,
    );
  }
}

// Everything the paper workspace shows for one draft version.
class Workspace {
  Workspace({
    required this.paperVersionId,
    required this.paperStatus,
    required this.courseCode,
    required this.courseTitle,
    required this.isEditable,
    required this.isSetter,
    required this.isContributor,
    required this.rowVersion,
    required this.requiredMarks,
    required this.mainMarks,
    required this.topics,
    required this.clos,
    required this.mainItems,
    required this.extraItems,
    required this.trashCount,
    this.assignmentsAvailable = false,
    this.assignments = const [],
    this.assignableTeachers = const [],
  });

  final int paperVersionId;
  final String paperStatus;
  final String courseCode;
  final String courseTitle;
  final bool isEditable;
  final bool isSetter;
  final bool isContributor;
  // Sent back with every change; the server refuses a stale one.
  final String rowVersion;
  final double requiredMarks;
  final double mainMarks;
  // The locked common topics; questions may use no others.
  final List<OutlineTopic> topics;
  final List<WorkspaceClo> clos;
  final List<WorkspaceItem> mainItems;
  final List<WorkspaceItem> extraItems;
  final int trashCount;
  // False when the server cannot save assignments.
  final bool assignmentsAvailable;
  final List<QuestionAssignment> assignments;
  // Filled for the setter only.
  final List<AssignableTeacher> assignableTeachers;

  // The Full Paper in order: written questions and assigned places.
  List<PaperPosition> fullPaper() {
    final List<PaperPosition> positions = [];
    int next = 0;
    for (final WorkspaceItem item in mainItems) {
      while (next < assignments.length &&
          assignments[next].sortOrder < item.sortOrder) {
        positions.add(PaperPosition(assignment: assignments[next]));
        next = next + 1;
      }
      positions.add(PaperPosition(item: item));
    }
    while (next < assignments.length) {
      positions.add(PaperPosition(assignment: assignments[next]));
      next = next + 1;
    }
    return positions;
  }

  WorkspaceItem? item(int paperItemId) {
    for (final WorkspaceItem item in [...mainItems, ...extraItems]) {
      if (item.paperItemId == paperItemId) {
        return item;
      }
    }
    return null;
  }

  static List<WorkspaceItem> _items(dynamic json) {
    final List<WorkspaceItem> items = [];
    for (final dynamic item in json as List<dynamic>) {
      items.add(WorkspaceItem.fromJson(item as Map<String, dynamic>));
    }
    return items;
  }

  factory Workspace.fromJson(Map<String, dynamic> json) {
    final List<WorkspaceClo> clos = [];
    for (final dynamic entry in json['examClos'] as List<dynamic>) {
      final Map<String, dynamic> clo = entry as Map<String, dynamic>;
      clos.add(
        WorkspaceClo(
          examCloId: clo['examCloId'] as int,
          code: clo['cloCode'] as String,
          statement: clo['cloStatement'] as String,
        ),
      );
    }
    final List<QuestionAssignment> assignments = [];
    for (final dynamic entry
        in json['assignments'] as List<dynamic>? ?? const []) {
      assignments.add(
        QuestionAssignment.fromJson(entry as Map<String, dynamic>),
      );
    }
    final List<AssignableTeacher> teachers = [];
    for (final dynamic entry
        in json['assignableTeachers'] as List<dynamic>? ?? const []) {
      final Map<String, dynamic> teacher = entry as Map<String, dynamic>;
      teachers.add(
        AssignableTeacher(
          userId: teacher['userId'] as int,
          fullName: teacher['fullName'] as String,
        ),
      );
    }
    return Workspace(
      assignmentsAvailable: json['assignmentsAvailable'] as bool? ?? false,
      assignments: assignments,
      assignableTeachers: teachers,
      paperVersionId: json['paperVersionId'] as int,
      paperStatus: json['paperStatus'] as String,
      courseCode: json['courseCode'] as String,
      courseTitle: json['courseTitle'] as String,
      isEditable: json['isEditable'] as bool,
      isSetter: json['isSetter'] as bool,
      isContributor: json['isContributor'] as bool,
      rowVersion: json['rowVersion'] as String,
      requiredMarks: (json['requiredMarks'] as num).toDouble(),
      mainMarks: (json['mainMarks'] as num).toDouble(),
      topics: OutlineTopic.list(json['commonTopics']),
      clos: clos,
      mainItems: _items(json['mainItems']),
      extraItems: _items(json['extraItems']),
      trashCount: json['trashCount'] as int,
    );
  }
}

// A question that was deleted from the draft.
class TrashItem {
  TrashItem({
    required this.paperItemId,
    required this.prompt,
    required this.originalPlacement,
    required this.removedBy,
    required this.removedAtUtc,
  });

  final int paperItemId;
  final String prompt;
  final String originalPlacement;
  final String removedBy;
  final DateTime removedAtUtc;

  factory TrashItem.fromJson(Map<String, dynamic> json) {
    return TrashItem(
      paperItemId: json['paperItemId'] as int,
      prompt: json['prompt'] as String,
      originalPlacement: json['originalPlacement'] as String,
      removedBy: json['removedBy'] as String,
      removedAtUtc: DateTime.parse(json['removedAtUtc'] as String),
    );
  }
}

// "10" for whole marks, "7.5" otherwise.
String marksText(double marks) {
  if (marks == marks.roundToDouble()) {
    return marks.toStringAsFixed(0);
  }
  return marks.toString();
}
