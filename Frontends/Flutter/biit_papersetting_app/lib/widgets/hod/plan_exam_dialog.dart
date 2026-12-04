import 'package:material_ui/material_ui.dart';

import '../../theme/app_dimensions.dart';
import '../../theme/app_typography.dart';
import '../shared/app_banner.dart';
import '../shared/app_button.dart';
import '../shared/app_text_field.dart';

// Plans the exam. It returns null when it worked, or the message to show.
typedef PlanExamAction = Future<String?> Function(int marks, int minutes);

// Asks the total marks and duration of an exam that is not planned yet.
// Returns true after a successful save.
// This dialog is not drawn in Figma; it follows the other dialogs.
//
// Used in: HOD "Assign Paper".
class PlanExamDialog extends StatefulWidget {
  const PlanExamDialog({super.key, required this.title, required this.onSave});

  final String title;
  final PlanExamAction onSave;

  @override
  State<PlanExamDialog> createState() {
    return _PlanExamDialogState();
  }
}

class _PlanExamDialogState extends State<PlanExamDialog> {
  final GlobalKey<FormState> _formKey = GlobalKey<FormState>();
  final TextEditingController _marks = TextEditingController();
  final TextEditingController _minutes = TextEditingController();
  bool _busy = false;
  String? _error;

  @override
  void dispose() {
    _marks.dispose();
    _minutes.dispose();
    super.dispose();
  }

  String? _checkNumber(String? value, int highest) {
    final int? number = int.tryParse((value ?? '').trim());
    if (number == null || number < 1 || number > highest) {
      return 'Enter a number from 1 to $highest.';
    }
    return null;
  }

  Future<void> _save() async {
    final FormState? form = _formKey.currentState;
    if (_busy || form == null || !form.validate()) {
      return;
    }
    setState(() {
      _busy = true;
      _error = null;
    });
    final String? problem = await widget.onSave(
      int.parse(_marks.text.trim()),
      int.parse(_minutes.text.trim()),
    );
    if (!mounted) {
      return;
    }
    if (problem == null) {
      Navigator.pop(context, true);
    } else {
      setState(() {
        _busy = false;
        _error = problem;
      });
    }
  }

  @override
  Widget build(BuildContext context) {
    final List<Widget> column = [
      Text(widget.title, style: AppTextStyles.dialogTitle),
      const SizedBox(height: AppSpacing.lg),
      AppTextField(
        label: 'Total marks',
        controller: _marks,
        keyboardType: TextInputType.number,
        enabled: !_busy,
        validator: (String? value) {
          return _checkNumber(value, 1000);
        },
      ),
      const SizedBox(height: AppSpacing.md),
      AppTextField(
        label: 'Duration (minutes)',
        controller: _minutes,
        keyboardType: TextInputType.number,
        enabled: !_busy,
        validator: (String? value) {
          return _checkNumber(value, 600);
        },
      ),
      const SizedBox(height: AppSpacing.md),
    ];
    final String? problem = _error;
    if (problem != null) {
      column.add(AppBanner(message: problem, tone: BannerTone.error));
      column.add(const SizedBox(height: AppSpacing.md));
    }
    VoidCallback? cancel = () {
      Navigator.pop(context, false);
    };
    if (_busy) {
      cancel = null;
    }
    column.add(
      Row(
        children: [
          Expanded(
            child: AppButton(
              label: 'Cancel',
              variant: AppButtonVariant.light,
              expand: true,
              onPressed: cancel,
            ),
          ),
          const SizedBox(width: AppSpacing.md),
          Expanded(
            child: AppButton(
              label: 'Plan exam',
              expand: true,
              busy: _busy,
              onPressed: _save,
            ),
          ),
        ],
      ),
    );
    return Dialog(
      insetPadding: const EdgeInsets.all(AppSpacing.screen),
      child: SingleChildScrollView(
        padding: const EdgeInsets.all(AppSpacing.xxl),
        child: Form(
          key: _formKey,
          child: Column(
            mainAxisSize: MainAxisSize.min,
            crossAxisAlignment: CrossAxisAlignment.start,
            children: column,
          ),
        ),
      ),
    );
  }
}
