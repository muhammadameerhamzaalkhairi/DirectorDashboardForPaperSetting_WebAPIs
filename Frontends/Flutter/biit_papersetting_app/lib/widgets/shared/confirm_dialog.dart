import 'package:material_ui/material_ui.dart';

import '../../theme/app_colors.dart';
import '../../theme/app_dimensions.dart';
import '../../theme/app_typography.dart';
import 'app_banner.dart';
import 'app_button.dart';
import 'app_text_field.dart';

// Runs the confirmed action. It returns null when it worked, or a message that
// the dialog shows so the user can fix the problem and try again.
typedef ConfirmAction = Future<String?> Function(String comment);

// Opens the dialog and returns true when the action succeeded.
Future<bool> showConfirmDialog(
  BuildContext context,
  ConfirmDialog dialog,
) async {
  final bool? done = await showDialog<bool>(
    context: context,
    // While the action runs, a tap outside must not close the dialog.
    barrierDismissible: false,
    builder: (BuildContext dialogContext) {
      return dialog;
    },
  );
  return done == true;
}

// A question with Cancel and Confirm. With commentLabel it also asks for text,
// as in "Request changes".
//
// Used in: approve paper, request changes, publish workbook, confirm
// datesheet, end handover, submit paper, sign out and delete actions.
class ConfirmDialog extends StatefulWidget {
  const ConfirmDialog({
    super.key,
    required this.title,
    required this.message,
    required this.confirmLabel,
    required this.onConfirm,
    this.helper,
    this.destructive = false,
    this.commentLabel,
    this.commentHint,
  });

  final String title;
  final String message;
  final String confirmLabel;
  final ConfirmAction onConfirm;
  // Smaller line under the message or under the comment box.
  final String? helper;
  // Red accent bar and red confirm button.
  final bool destructive;
  // When given, a required comment box is shown.
  final String? commentLabel;
  final String? commentHint;

  @override
  State<ConfirmDialog> createState() {
    return _ConfirmDialogState();
  }
}

class _ConfirmDialogState extends State<ConfirmDialog> {
  final GlobalKey<FormState> _formKey = GlobalKey<FormState>();
  final TextEditingController _comment = TextEditingController();
  bool _busy = false;
  String? _error;

  @override
  void dispose() {
    _comment.dispose();
    super.dispose();
  }

  Future<void> _confirm() async {
    // 1. Check the comment box, if there is one.
    final FormState? form = _formKey.currentState;
    if (form == null || !form.validate()) {
      return;
    }
    // 2. Show the spinner and run the action.
    setState(() {
      _busy = true;
      _error = null;
    });
    final String? problem = await widget.onConfirm(_comment.text.trim());
    if (!mounted) {
      return;
    }
    // 3. Close on success, otherwise show the problem.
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
    Color accent = AppColors.approveAccent;
    AppButtonVariant variant = AppButtonVariant.primary;
    if (widget.destructive) {
      accent = AppColors.changesAccent;
      variant = AppButtonVariant.danger;
    }

    final List<Widget> column = [
      Container(
        width: AppSizes.dragHandleWidth,
        height: AppSizes.progressBar,
        decoration: BoxDecoration(
          color: accent,
          borderRadius: BorderRadius.circular(AppRadius.xs),
        ),
      ),
      const SizedBox(height: AppSpacing.lg),
      Text(
        widget.title,
        style: AppTextStyles.dialogTitle.copyWith(
          color: AppColors.textDialogTitle,
        ),
      ),
      const SizedBox(height: AppSpacing.md),
      Text(
        widget.message,
        style: AppTextStyles.body.copyWith(color: AppColors.textSlate),
      ),
    ];

    final String? commentLabel = widget.commentLabel;
    if (commentLabel != null) {
      column.add(const SizedBox(height: AppSpacing.md));
      column.add(
        AppTextField(
          label: commentLabel,
          hint: widget.commentHint,
          controller: _comment,
          lines: 4,
          enabled: !_busy,
          validator: (String? value) {
            if (value == null || value.trim().isEmpty) {
              return 'Write a comment first.';
            }
            return null;
          },
        ),
      );
    }

    final String? helper = widget.helper;
    if (helper != null) {
      column.add(const SizedBox(height: AppSpacing.xs));
      column.add(Text(helper, style: AppTextStyles.caption));
    }

    final String? error = _error;
    if (error != null) {
      column.add(const SizedBox(height: AppSpacing.md));
      column.add(AppBanner(message: error, tone: BannerTone.error));
    }

    VoidCallback? cancel = () {
      Navigator.pop(context, false);
    };
    if (_busy) {
      cancel = null;
    }
    column.add(const SizedBox(height: AppSpacing.xxl));
    column.add(
      Row(
        children: [
          Expanded(
            flex: 2,
            child: AppButton(
              label: 'Cancel',
              variant: AppButtonVariant.light,
              expand: true,
              onPressed: cancel,
            ),
          ),
          const SizedBox(width: AppSpacing.md),
          Expanded(
            flex: 3,
            child: AppButton(
              label: widget.confirmLabel,
              variant: variant,
              expand: true,
              busy: _busy,
              onPressed: _confirm,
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
