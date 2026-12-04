import 'package:material_ui/material_ui.dart';

import '../../theme/app_dimensions.dart';
import '../../theme/app_typography.dart';
import '../shared/app_banner.dart';
import '../shared/app_button.dart';
import '../shared/app_text_field.dart';

// Saves the edited cells (column name to value). It returns null when it
// worked, or the message to show in the dialog.
typedef RowSaveAction = Future<String?> Function(Map<String, String> values);

// Edits one row of the workbook preview. Returns true after a successful save.
// This dialog is not drawn in Figma; it follows the other dialogs.
//
// Used in: workbook preview.
class RowEditDialog extends StatefulWidget {
  const RowEditDialog({
    super.key,
    required this.title,
    required this.values,
    required this.onSave,
    this.secretColumn,
  });

  final String title;
  // Current cells: column name to value.
  final Map<String, String> values;
  final RowSaveAction onSave;
  // This column is typed hidden, for example a new password.
  final String? secretColumn;

  @override
  State<RowEditDialog> createState() {
    return _RowEditDialogState();
  }
}

class _RowEditDialogState extends State<RowEditDialog> {
  final Map<String, TextEditingController> _controllers = {};
  bool _busy = false;
  String? _error;

  @override
  void initState() {
    super.initState();
    for (final String column in widget.values.keys) {
      _controllers[column] = TextEditingController(text: widget.values[column]);
    }
  }

  @override
  void dispose() {
    for (final TextEditingController controller in _controllers.values) {
      controller.dispose();
    }
    super.dispose();
  }

  Future<void> _save() async {
    setState(() {
      _busy = true;
      _error = null;
    });
    final Map<String, String> edited = {};
    for (final String column in _controllers.keys) {
      edited[column] = _controllers[column]!.text.trim();
    }
    final String? problem = await widget.onSave(edited);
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
    ];
    for (final String name in _controllers.keys) {
      String? hint;
      final bool secret = name == widget.secretColumn;
      if (secret) {
        hint = 'Leave empty to keep it';
      }
      column.add(
        AppTextField(
          label: name,
          hint: hint,
          controller: _controllers[name],
          isPassword: secret,
          enabled: !_busy,
        ),
      );
      column.add(const SizedBox(height: AppSpacing.md));
    }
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
              label: 'Save row',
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
        child: Column(
          mainAxisSize: MainAxisSize.min,
          crossAxisAlignment: CrossAxisAlignment.start,
          children: column,
        ),
      ),
    );
  }
}
