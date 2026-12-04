// The rules checked before a paper is submitted, and the result.

class ChecklistRule {
  ChecklistRule({
    required this.key,
    required this.label,
    required this.passed,
    required this.details,
  });

  final String key;
  final String label;
  final bool passed;
  final List<String> details;

  factory ChecklistRule.fromJson(Map<String, dynamic> json) {
    final List<String> details = [];
    for (final dynamic detail in json['details'] as List<dynamic>) {
      details.add(detail as String);
    }
    return ChecklistRule(
      key: json['key'] as String,
      label: json['label'] as String,
      passed: json['passed'] as bool,
      details: details,
    );
  }
}

class Checklist {
  Checklist({required this.canSubmit, required this.rules});

  final bool canSubmit;
  final List<ChecklistRule> rules;

  factory Checklist.fromJson(Map<String, dynamic> json) {
    final List<ChecklistRule> rules = [];
    for (final dynamic rule in json['items'] as List<dynamic>) {
      rules.add(ChecklistRule.fromJson(rule as Map<String, dynamic>));
    }
    return Checklist(canSubmit: json['canSubmit'] as bool, rules: rules);
  }
}

class SubmissionResult {
  SubmissionResult({required this.submissionId, required this.revisionNumber});

  final int submissionId;
  final int revisionNumber;

  factory SubmissionResult.fromJson(Map<String, dynamic> json) {
    return SubmissionResult(
      submissionId: json['submissionId'] as int,
      revisionNumber: json['revisionNumber'] as int,
    );
  }
}
