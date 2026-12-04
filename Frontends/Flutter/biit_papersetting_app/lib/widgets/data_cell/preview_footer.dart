import 'package:material_ui/material_ui.dart';

import '../../theme/app_dimensions.dart';
import '../shared/app_button.dart';

// The fixed bottom of an import preview: "Re-upload File" and the confirm
// button, which is disabled when onConfirm is null.
//
// Used in: workbook preview.
class PreviewFooter extends StatelessWidget {
  const PreviewFooter({
    super.key,
    required this.confirmLabel,
    required this.onReupload,
    required this.onConfirm,
    this.reuploadLabel = 'Re-upload File',
  });

  final String confirmLabel;
  final String reuploadLabel;
  final VoidCallback onReupload;
  final VoidCallback? onConfirm;

  @override
  Widget build(BuildContext context) {
    return Padding(
      padding: const EdgeInsets.fromLTRB(
        AppSpacing.screen,
        AppSpacing.xs,
        AppSpacing.screen,
        AppSpacing.screen,
      ),
      child: Column(
        mainAxisSize: MainAxisSize.min,
        children: [
          TextLinkButton(label: reuploadLabel, onPressed: onReupload),
          const SizedBox(height: AppSpacing.xs),
          AppButton(label: confirmLabel, expand: true, onPressed: onConfirm),
        ],
      ),
    );
  }
}

// "Previous" and "Next" under a long table, with the visible row range.
//
// Used in: workbook preview.
class PageBar extends StatelessWidget {
  const PageBar({
    super.key,
    required this.label,
    required this.onPrevious,
    required this.onNext,
  });

  final String label;
  // Null disables the button, on the first or last page.
  final VoidCallback? onPrevious;
  final VoidCallback? onNext;

  @override
  Widget build(BuildContext context) {
    return Row(
      children: [
        AppButton(
          label: 'Previous',
          variant: AppButtonVariant.light,
          size: AppButtonSize.small,
          onPressed: onPrevious,
        ),
        Expanded(child: Center(child: Text(label))),
        AppButton(
          label: 'Next',
          variant: AppButtonVariant.light,
          size: AppButtonSize.small,
          onPressed: onNext,
        ),
      ],
    );
  }
}
