import 'course_exam.dart';

// A teacher who can set the paper of an exam.
class SetterChoice {
  SetterChoice({
    required this.teacherUserId,
    required this.fullName,
    required this.sections,
  });

  final int teacherUserId;
  final String fullName;
  final List<String> sections;

  factory SetterChoice.fromJson(Map<String, dynamic> json) {
    final List<String> sections = [];
    for (final dynamic section in json['sections'] as List<dynamic>) {
      sections.add(section as String);
    }
    return SetterChoice(
      teacherUserId: json['teacherUserId'] as int,
      fullName: json['fullName'] as String,
      sections: sections,
    );
  }
}

// One CLO of the course with its proposals and the HOD's confirmation.
class ExamClo {
  ExamClo({
    required this.cloId,
    required this.code,
    required this.statement,
    required this.proposedBy,
    required this.confirmed,
    required this.preselected,
    this.proposedByMe = false,
  });

  final int cloId;
  final String code;
  final String statement;
  // Names of the teachers who proposed it.
  final List<String> proposedBy;
  final bool confirmed;
  // The confirmed set, or every proposed CLO before confirmation.
  final bool preselected;
  // Part of the signed-in teacher's own proposal.
  final bool proposedByMe;

  factory ExamClo.fromJson(Map<String, dynamic> json) {
    final List<String> names = [];
    for (final dynamic name in json['proposedBy'] as List<dynamic>) {
      names.add(name as String);
    }
    return ExamClo(
      cloId: json['cloId'] as int,
      code: json['cloCode'] as String,
      statement: json['cloStatement'] as String,
      proposedBy: names,
      confirmed: json['confirmed'] as bool,
      preselected: json['preselected'] as bool,
      proposedByMe: json['proposedByMe'] == true,
    );
  }
}

// What the HOD needs to plan one exam (ExamPlanningResponse).
class ExamPlanning {
  ExamPlanning({
    required this.exam,
    required this.setterChoices,
    required this.clos,
    this.defaultSetterUserId,
  });

  final CourseExam exam;
  final List<SetterChoice> setterChoices;
  final List<ExamClo> clos;
  // The Section A teacher, when there is exactly one.
  final int? defaultSetterUserId;

  Set<int> get confirmedIds {
    final Set<int> ids = {};
    for (final ExamClo clo in clos) {
      if (clo.confirmed) {
        ids.add(clo.cloId);
      }
    }
    return ids;
  }

  Set<int> get preselectedIds {
    final Set<int> ids = {};
    for (final ExamClo clo in clos) {
      if (clo.preselected) {
        ids.add(clo.cloId);
      }
    }
    return ids;
  }

  factory ExamPlanning.fromJson(Map<String, dynamic> json) {
    final List<SetterChoice> choices = [];
    for (final dynamic item in json['setterChoices'] as List<dynamic>) {
      choices.add(SetterChoice.fromJson(item as Map<String, dynamic>));
    }
    final List<ExamClo> clos = [];
    for (final dynamic item in json['clos'] as List<dynamic>) {
      clos.add(ExamClo.fromJson(item as Map<String, dynamic>));
    }
    return ExamPlanning(
      exam: CourseExam.fromJson(json['exam'] as Map<String, dynamic>),
      setterChoices: choices,
      clos: clos,
      defaultSetterUserId: json['defaultSetterUserId'] as int?,
    );
  }
}
