import 'package:material_ui/material_ui.dart';

import '../../theme/app_dimensions.dart';
import '../../theme/app_typography.dart';
import '../shared/app_button.dart';
import '../shared/bottom_sheet_frame.dart';

// What the user chose to do with a question.
enum RemoveChoice { moveToExtras, delete }

// "Remove Q2 from Paper?" Closes with a RemoveChoice, or null for Cancel.
//
// Used in: teacher paper workspace.
class RemoveQuestionSheet extends StatelessWidget {
  const RemoveQuestionSheet({super.key, required this.numberLabel});

  // For example "Q2".
  final String numberLabel;

  @override
  Widget build(BuildContext context) {
    return BottomSheetFrame(
      title: 'Remove $numberLabel from Paper?',
      closeAsIcon: true,
      children: [
        AppButton(
          label: 'Move to Extras',
          expand: true,
          onPressed: () {
            Navigator.pop(context, RemoveChoice.moveToExtras);
          },
        ),
        const SizedBox(height: AppSpacing.xxs),
        const Text(
          'Excluded from paper total and Preview',
          textAlign: TextAlign.center,
          style: AppTextStyles.caption,
        ),
        const SizedBox(height: AppSpacing.lg),
        AppButton(
          label: 'Delete Question',
          variant: AppButtonVariant.danger,
          expand: true,
          onPressed: () {
            Navigator.pop(context, RemoveChoice.delete);
          },
        ),
        const SizedBox(height: AppSpacing.xxs),
        const Text(
          'You can undo this deletion.',
          textAlign: TextAlign.center,
          style: AppTextStyles.caption,
        ),
        const SizedBox(height: AppSpacing.lg),
        AppButton(
          label: 'Cancel',
          variant: AppButtonVariant.light,
          expand: true,
          onPressed: () {
            Navigator.pop(context);
          },
        ),
      ],
    );
  }
}
