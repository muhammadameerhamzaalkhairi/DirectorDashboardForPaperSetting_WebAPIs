// The exam every dashboard works with (CurrentExamResponse).
class CurrentExam {
  CurrentExam({required this.isSet, this.sessionName, this.examType});

  // False until Data Cell confirms a datesheet.
  final bool isSet;
  // For example "Fall 2026".
  final String? sessionName;
  // "Mid" or "Final".
  final String? examType;

  factory CurrentExam.fromJson(Map<String, dynamic> json) {
    return CurrentExam(
      isSet: json['isSet'] as bool,
      sessionName: json['sessionName'] as String?,
      examType: json['examType'] as String?,
    );
  }

  // "Fall 2026 - Mid Term", or null when no exam is current.
  String? get label {
    if (!isSet) {
      return null;
    }
    return '$sessionName - $examType Term';
  }
}
