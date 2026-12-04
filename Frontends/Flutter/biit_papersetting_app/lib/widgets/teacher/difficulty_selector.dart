import 'package:material_ui/material_ui.dart';

import '../../theme/app_colors.dart';
import '../../theme/app_dimensions.dart';
import '../../theme/app_typography.dart';
import '../shared/question_content.dart';
import '../shared/status_badge.dart';

// Three buttons: Easy, Med and Hard. The values sent to the API are
// "Easy", "Medium" and "Hard".
//
// Used in: question editor.
class DifficultySelector extends StatelessWidget {
  const DifficultySelector({
    super.key,
    required this.value,
    required this.onChanged,
  });

  final String? value;
  // Null makes the selector read-only.
  final ValueChanged<String>? onChanged;

  @override
  Widget build(BuildContext context) {
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      mainAxisSize: MainAxisSize.min,
      children: [
        const Text('Difficulty', style: AppTextStyles.label),
        const SizedBox(height: AppSpacing.xxs),
        Row(
          children: [
            _option('Easy', 'Easy'),
            const SizedBox(width: AppSpacing.xs),
            _option('Med', 'Medium'),
            const SizedBox(width: AppSpacing.xs),
            _option('Hard', 'Hard'),
          ],
        ),
      ],
    );
  }

  Widget _option(String label, String level) {
    final bool selected = value == level;
    Color fill = AppColors.surface;
    Color text = AppColors.textSecondary;
    Color outline = AppColors.borderInput;
    if (selected) {
      final StatusTone tone = difficultyTone(level);
      fill = toneFill(tone);
      text = toneText(tone);
      outline = text;
    }
    VoidCallback? tap;
    final ValueChanged<String>? change = onChanged;
    if (change != null) {
      tap = () {
        change(level);
      };
    }
    return Expanded(
      child: InkWell(
        onTap: tap,
        borderRadius: BorderRadius.circular(AppRadius.input),
        child: Container(
          height: AppSizes.fieldCompact,
          alignment: Alignment.center,
          decoration: BoxDecoration(
            color: fill,
            borderRadius: BorderRadius.circular(AppRadius.input),
            border: Border.all(color: outline),
          ),
          child: Text(label, style: AppTextStyles.chip.copyWith(color: text)),
        ),
      ),
    );
  }
}
