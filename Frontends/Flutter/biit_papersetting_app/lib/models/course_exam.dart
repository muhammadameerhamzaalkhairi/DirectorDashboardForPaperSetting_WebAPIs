// One Mid or Final exam of a course (CourseExamSummaryResponse).
class CourseExam {
  CourseExam({
    required this.courseExamId,
    required this.offeringId,
    required this.courseCode,
    required this.courseTitle,
    required this.sessionName,
    required this.examType,
    required this.departmentCode,
    required this.scopeLocked,
    required this.isCurrentExam,
    required this.confirmedCloCount,
    required this.proposalCount,
    this.paperId,
    this.paperStatus,
    this.setterUserId,
    this.setterName,
    this.dueAtLocal,
  });

  final int courseExamId;
  final int offeringId;
  final String courseCode;
  final String courseTitle;
  final String sessionName;
  // "Mid" or "Final".
  final String examType;
  final String departmentCode;
  // True once drafting started: the CLOs can no longer change.
  final bool scopeLocked;
  final bool isCurrentExam;
  final int confirmedCloCount;
  final int proposalCount;
  // Null until a setter has been assigned.
  final int? paperId;
  // For example "ASSIGNED" or "SUBMITTED"; null while there is no paper.
  final String? paperStatus;
  final int? setterUserId;
  final String? setterName;
  // The submission deadline as "yyyy-MM-dd HH:mm", Pakistan time.
  final String? dueAtLocal;

  // From these states on the setter can no longer be changed.
  bool get setterLocked {
    final String? status = paperStatus;
    if (status == null) {
      return false;
    }
    const List<String> locked = [
      'SUBMITTED',
      'HOD_REVIEWED',
      'APPROVED',
      'RECEIVED',
      'ARCHIVED',
    ];
    return locked.contains(status);
  }

  factory CourseExam.fromJson(Map<String, dynamic> json) {
    final Map<String, dynamic>? setter =
        json['setter'] as Map<String, dynamic>?;
    int? setterUserId;
    String? setterName;
    String? dueAtLocal;
    if (setter != null) {
      setterUserId = setter['userId'] as int;
      setterName = setter['fullName'] as String;
      dueAtLocal = setter['dueAtLocal'] as String?;
    }
    return CourseExam(
      courseExamId: json['courseExamId'] as int,
      offeringId: json['offeringId'] as int,
      courseCode: json['courseCode'] as String,
      courseTitle: json['courseTitle'] as String,
      sessionName: json['sessionName'] as String,
      examType: json['examType'] as String,
      departmentCode: json['leadDepartmentCode'] as String,
      scopeLocked: json['scopeLocked'] as bool,
      isCurrentExam: json['isCurrentExam'] as bool,
      confirmedCloCount: json['confirmedCloCount'] as int,
      proposalCount: json['proposalCount'] as int,
      paperId: json['paperId'] as int?,
      paperStatus: json['paperStatus'] as String?,
      setterUserId: setterUserId,
      setterName: setterName,
      dueAtLocal: dueAtLocal,
    );
  }
}

// A course with its Mid and Final exam. Either may not be planned yet.
class CourseGroup {
  CourseGroup({
    required this.offeringId,
    required this.courseCode,
    required this.courseTitle,
  });

  final int offeringId;
  final String courseCode;
  final String courseTitle;
  CourseExam? mid;
  CourseExam? finalExam;

  // The planned exams, Mid first.
  List<CourseExam> get planned {
    final List<CourseExam> exams = [];
    final CourseExam? first = mid;
    if (first != null) {
      exams.add(first);
    }
    final CourseExam? second = finalExam;
    if (second != null) {
      exams.add(second);
    }
    return exams;
  }

  // Assigned when every planned exam has a setter.
  bool get assigned {
    for (final CourseExam exam in planned) {
      if (exam.setterUserId == null) {
        return false;
      }
    }
    return true;
  }

  // Groups a list of exams by course offering, keeping the list's order.
  static List<CourseGroup> from(List<CourseExam> exams) {
    final Map<int, CourseGroup> groups = {};
    for (final CourseExam exam in exams) {
      CourseGroup? group = groups[exam.offeringId];
      if (group == null) {
        group = CourseGroup(
          offeringId: exam.offeringId,
          courseCode: exam.courseCode,
          courseTitle: exam.courseTitle,
        );
        groups[exam.offeringId] = group;
      }
      if (exam.examType == 'Mid') {
        group.mid = exam;
      } else {
        group.finalExam = exam;
      }
    }
    return groups.values.toList();
  }
}
