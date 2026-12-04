import 'package:material_ui/material_ui.dart';

import '../../models/datesheet_preview.dart';
import '../../services/api_exception.dart';
import '../../services/datesheet_service.dart';
import '../../theme/app_dimensions.dart';
import '../../widgets/data_cell/datesheet_summary_card.dart';
import '../../widgets/data_cell/import_widgets.dart';
import '../../widgets/shared/app_banner.dart';
import '../../widgets/shared/app_button.dart';
import '../../widgets/shared/confirm_dialog.dart';
import '../../widgets/shared/headers.dart';
import '../../widgets/shared/result_dialog.dart';

// What was read from the uploaded datesheet. "Confirm & Set Current" makes it
// the current exam. The screen closes with true after a confirmation.
class DatesheetPreviewScreen extends StatefulWidget {
  const DatesheetPreviewScreen({
    super.key,
    required this.service,
    required this.preview,
  });

  final DatesheetService service;
  final DatesheetPreview preview;

  @override
  State<DatesheetPreviewScreen> createState() {
    return _DatesheetPreviewScreenState();
  }
}

class _DatesheetPreviewScreenState extends State<DatesheetPreviewScreen> {
  late DatesheetPreview _preview;
  // Set once the datesheet has been confirmed.
  DatesheetResult? _result;

  @override
  void initState() {
    super.initState();
    _preview = widget.preview;
  }

  // "Fall 2026 Mid", or a dash when the sheet could not be read.
  String _examName() {
    final String? session = _preview.sessionName;
    final String? type = _preview.examType;
    if (session == null || type == null) {
      return '-';
    }
    return '$session $type';
  }

  String _valueOr(String? value) {
    if (value == null) {
      return '-';
    }
    return value;
  }

  List<SummaryRow> _fields() {
    String date = _valueOr(_preview.firstExamDate);
    final String? day = _preview.firstExamDay;
    if (day != null) {
      date = '$date ($day)';
    }
    String current = 'Not set';
    final String? label = _preview.currentExam.label;
    if (label != null) {
      current = label;
    }
    final List<SummaryRow> rows = [
      SummaryRow('Heading', _preview.headingText),
      SummaryRow('Session', _valueOr(_preview.sessionName)),
      SummaryRow('Exam type', _valueOr(_preview.examType)),
      SummaryRow('First exam date', date),
      SummaryRow('First exam starts', _valueOr(_preview.firstExamStartTime)),
      SummaryRow('Submission due', _valueOr(_preview.submissionDueAtLocal)),
      SummaryRow('Current exam now', current),
    ];
    return rows;
  }

  // ---------- Confirming ----------

  Future<void> _confirm() async {
    String message =
        '${_examName()} becomes the current exam for every role. Papers are '
        'due by ${_valueOr(_preview.submissionDueAtLocal)} (Pakistan time).';
    if (!_preview.cycleExists) {
      message = '$message The exam cycle will be created.';
    }
    final bool done = await showConfirmDialog(
      context,
      ConfirmDialog(
        title: 'Set as current exam?',
        message: message,
        confirmLabel: 'Confirm',
        onConfirm: (String comment) async {
          return _send();
        },
      ),
    );
    final DatesheetResult? result = _result;
    if (done && result != null && mounted) {
      await _showResult(result);
    }
  }

  // Returns null when it worked, or the message for the confirm dialog.
  Future<String?> _send() async {
    try {
      final DatesheetResult result = await widget.service.confirm(
        _preview.previewId,
      );
      if (mounted) {
        setState(() {
          _result = result;
        });
      }
      return null;
    } on ApiException catch (error) {
      // The database changed since the upload: show the new errors.
      if (error.code == 'PREVIEW_HAS_ERRORS') {
        await _reload();
        return error.explain();
      }
      // No answer: the confirmation may or may not have finished.
      if (error.statusCode == 0) {
        return '${error.message} It is safe to try again: the same preview '
            'is never confirmed twice.';
      }
      return error.message;
    }
  }

  Future<void> _reload() async {
    try {
      final DatesheetPreview preview = await widget.service.load(
        _preview.previewId,
      );
      if (mounted) {
        setState(() {
          _preview = preview;
        });
      }
    } on ApiException {
      // The dialog already shows why confirming failed.
    }
  }

  Future<void> _showResult(DatesheetResult result) async {
    final NavigatorState navigator = Navigator.of(context);
    String? message;
    if (result.alreadyConfirmed) {
      message = 'This datesheet had already been confirmed.';
    }
    String? footnote;
    if (result.examCycleCreated) {
      footnote = 'A new exam cycle was created.';
    }
    final List<SummaryRow> rows = [
      SummaryRow('Current exam', _valueOr(result.currentExam.label)),
      SummaryRow('Revision', '${result.revisionNumber}'),
      SummaryRow('Submission due', _valueOr(_preview.submissionDueAtLocal)),
    ];
    final bool? done = await showDialog<bool>(
      context: context,
      barrierDismissible: false,
      builder: (BuildContext dialogContext) {
        return ResultDialog(
          title: 'Date Sheet Confirmed!',
          message: message,
          summaryTitle: 'Current Exam',
          rows: rows,
          footnote: footnote,
          primaryLabel: 'Done',
          onPrimary: () {
            Navigator.pop(dialogContext, true);
          },
        );
      },
    );
    if (done == true && mounted) {
      navigator.pop(true);
    }
  }

  void _leave() {
    Navigator.pop(context, _result != null);
  }

  @override
  Widget build(BuildContext context) {
    final bool confirmed = _result != null;
    List<String> warnings = _preview.warnings;
    String leaveLabel = 'Re-upload File';
    final List<Widget> content = [
      const ImportStepper(currentStep: 1),
      const SizedBox(height: AppSpacing.lg),
      FileNameRow(fileName: _preview.fileName),
      const SizedBox(height: AppSpacing.md),
    ];
    if (confirmed) {
      // The old warnings described the state before confirming.
      warnings = [];
      leaveLabel = 'Back to Home';
      content.add(
        const AppBanner(
          message: 'This datesheet is now the current exam.',
          tone: BannerTone.success,
        ),
      );
      content.add(const SizedBox(height: AppSpacing.md));
    }
    content.add(
      DatesheetSummaryCard(
        fields: _fields(),
        errors: _preview.errors,
        warnings: warnings,
        canConfirm: _preview.canConfirm && !confirmed,
        onConfirm: _confirm,
      ),
    );
    content.add(const SizedBox(height: AppSpacing.md));
    content.add(
      Center(
        child: TextLinkButton(label: leaveLabel, onPressed: _leave),
      ),
    );

    return Scaffold(
      body: SafeArea(
        child: Column(
          children: [
            ScreenHeader(
              title: 'Preview Date Sheet',
              highlight: true,
              onBack: _leave,
            ),
            Expanded(
              child: SingleChildScrollView(
                padding: const EdgeInsets.all(AppSpacing.screen),
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.stretch,
                  children: content,
                ),
              ),
            ),
          ],
        ),
      ),
    );
  }
}
