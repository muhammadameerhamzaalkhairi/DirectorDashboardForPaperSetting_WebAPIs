import 'current_exam.dart';

// What the API read from an uploaded datesheet (DatesheetPreviewResponse).
// The current exam does not change until the preview is confirmed.
class DatesheetPreview {
  DatesheetPreview({
    required this.previewId,
    required this.fileName,
    required this.headingText,
    required this.currentExam,
    required this.cycleExists,
    required this.canConfirm,
    required this.errors,
    required this.warnings,
    this.sessionName,
    this.examType,
    this.firstExamDate,
    this.firstExamDay,
    this.firstExamStartTime,
    this.submissionDueAtLocal,
  });

  final String previewId;
  final String fileName;
  // Row 2 of the sheet, as written.
  final String headingText;
  // The exam that is current now, before confirming.
  final CurrentExam currentExam;
  // False when confirming will create the exam cycle.
  final bool cycleExists;
  final bool canConfirm;
  final List<String> errors;
  final List<String> warnings;
  // The detected values are null when the sheet could not be read.
  final String? sessionName;
  final String? examType;
  // yyyy-MM-dd
  final String? firstExamDate;
  final String? firstExamDay;
  // HH:mm, Pakistan time
  final String? firstExamStartTime;
  // yyyy-MM-dd HH:mm, Pakistan time
  final String? submissionDueAtLocal;

  factory DatesheetPreview.fromJson(Map<String, dynamic> json) {
    return DatesheetPreview(
      previewId: json['previewId'] as String,
      fileName: json['fileName'] as String,
      headingText: json['headingText'] as String,
      currentExam: CurrentExam.fromJson(
        json['currentExam'] as Map<String, dynamic>,
      ),
      cycleExists: json['examCycleId'] != null,
      canConfirm: json['canConfirm'] as bool,
      errors: _texts(json['errors']),
      warnings: _texts(json['warnings']),
      sessionName: json['sessionName'] as String?,
      examType: json['examType'] as String?,
      firstExamDate: json['firstExamDate'] as String?,
      firstExamDay: json['firstExamDay'] as String?,
      firstExamStartTime: json['firstExamStartTime'] as String?,
      submissionDueAtLocal: json['submissionDueAtLocal'] as String?,
    );
  }

  static List<String> _texts(dynamic list) {
    final List<String> texts = [];
    for (final dynamic item in list as List<dynamic>) {
      texts.add(item as String);
    }
    return texts;
  }
}

// What "Confirm & Set Current" did (DatesheetConfirmResponse).
class DatesheetResult {
  DatesheetResult({
    required this.revisionNumber,
    required this.examCycleCreated,
    required this.alreadyConfirmed,
    required this.currentExam,
  });

  final int revisionNumber;
  final bool examCycleCreated;
  // True when this repeats an earlier confirmation of the same preview.
  final bool alreadyConfirmed;
  final CurrentExam currentExam;

  factory DatesheetResult.fromJson(Map<String, dynamic> json) {
    return DatesheetResult(
      revisionNumber: json['revisionNumber'] as int,
      examCycleCreated: json['examCycleCreated'] as bool,
      alreadyConfirmed: json['alreadyConfirmed'] as bool,
      currentExam: CurrentExam.fromJson(
        json['currentExam'] as Map<String, dynamic>,
      ),
    );
  }
}
