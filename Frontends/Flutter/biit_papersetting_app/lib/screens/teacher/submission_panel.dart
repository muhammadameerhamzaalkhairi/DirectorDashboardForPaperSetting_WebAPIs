import 'package:material_ui/material_ui.dart';

import '../../models/submission.dart';
import '../../models/workspace.dart';
import '../../services/api_exception.dart';
import '../../services/submission_service.dart';
import '../../services/workspace_service.dart';
import '../../widgets/teacher/submission_checklist_sheet.dart';

// "Proceed to Decision": checks the draft and submits it to the Director.
// Closes with the result after a successful submission.
class SubmissionPanel extends StatefulWidget {
  const SubmissionPanel({
    super.key,
    required this.submissions,
    required this.drafts,
    required this.versionId,
    required this.onSimilarity,
  });

  final SubmissionService submissions;
  final WorkspaceService drafts;
  final int versionId;
  final VoidCallback onSimilarity;

  @override
  State<SubmissionPanel> createState() {
    return _SubmissionPanelState();
  }
}

class _SubmissionPanelState extends State<SubmissionPanel> {
  // Null while checking.
  Checklist? _checklist;
  // The draft the checklist was made for.
  String _rowVersion = '';
  bool _stale = false;
  bool _submitting = false;
  String? _error;

  @override
  void initState() {
    super.initState();
    _check();
  }

  // keep: an earlier refusal that should stay visible above the new result.
  Future<void> _check({String? keep}) async {
    setState(() {
      _checklist = null;
      _stale = false;
      _error = keep;
    });
    try {
      // The row version is read first, so a change made during or after the
      // check refuses the submission.
      final Workspace draft = await widget.drafts.load(widget.versionId);
      final Checklist checklist = await widget.submissions.checklist(
        widget.versionId,
      );
      if (mounted) {
        setState(() {
          _rowVersion = draft.rowVersion;
          _checklist = checklist;
        });
      }
    } on ApiException catch (error) {
      if (mounted) {
        setState(() {
          _checklist = Checklist(canSubmit: false, rules: []);
          _error = error.message;
        });
      }
    }
  }

  Future<void> _submit() async {
    if (_submitting) {
      return;
    }
    setState(() {
      _submitting = true;
      _error = null;
    });
    try {
      final SubmissionResult result = await widget.submissions.submit(
        widget.versionId,
        _rowVersion,
      );
      if (mounted) {
        Navigator.pop(context, result);
      }
    } on ApiException catch (error) {
      if (!mounted) {
        return;
      }
      setState(() {
        _submitting = false;
        _stale = error.code == 'VERSION_CONFLICT';
      });
      if (error.code != 'VERSION_CONFLICT') {
        await _check(keep: error.message);
      }
    }
  }

  @override
  Widget build(BuildContext context) {
    final Checklist? checklist = _checklist;
    final List<ChecklistItem> items = [];
    if (checklist != null) {
      for (final ChecklistRule rule in checklist.rules) {
        String? detail;
        if (rule.details.isNotEmpty) {
          detail = rule.details.join('\n');
        }
        items.add(
          ChecklistItem(rule.label, passed: rule.passed, detail: detail),
        );
      }
    }
    return SubmissionChecklistSheet(
      items: items,
      loading: checklist == null,
      submitting: _submitting,
      stale: _stale,
      errorMessage: _error,
      onSimilarity: widget.onSimilarity,
      onSubmit: _submit,
      onRecheck: _check,
    );
  }
}
