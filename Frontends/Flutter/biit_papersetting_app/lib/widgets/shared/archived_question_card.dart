import 'package:material_ui/material_ui.dart';

import '../../theme/app_colors.dart';
import '../../theme/app_dimensions.dart';
import '../../theme/app_typography.dart';
import 'section_card.dart';

// A read-only question of an archived paper with a copy button.
//
// Used in: archived paper preview sheet (Teacher, Director, Acting Director).
class ArchivedQuestionCard extends StatelessWidget {
  const ArchivedQuestionCard({
    super.key,
    required this.numberLabel,
    required this.marksLabel,
    required this.text,
    this.onCopy,
  });

  final String numberLabel;
  final String marksLabel;
  final String text;
  // Null hides the copy button (for roles that cannot paste).
  final VoidCallback? onCopy;

  @override
  Widget build(BuildContext context) {
    final List<Widget> top = [
      Expanded(
        child: Text(
          numberLabel,
          style: AppTextStyles.button.copyWith(color: AppColors.primary),
        ),
      ),
      Text(marksLabel, style: AppTextStyles.caption),
    ];
    if (onCopy != null) {
      top.add(
        IconButton(
          tooltip: 'Copy question',
          icon: const Icon(
            Icons.copy,
            size: AppSizes.iconSmall,
            color: AppColors.primary,
          ),
          onPressed: onCopy,
        ),
      );
    }
    return Padding(
      padding: const EdgeInsets.only(bottom: AppSpacing.md),
      child: SectionCard(
        outline: AppColors.border,
        shadow: false,
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Row(children: top),
            const SizedBox(height: AppSpacing.xs),
            Text(text, style: AppTextStyles.body),
          ],
        ),
      ),
    );
  }
}
