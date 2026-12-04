import 'package:material_ui/material_ui.dart';

import '../../theme/app_colors.dart';
import '../../theme/app_dimensions.dart';
import '../../theme/app_typography.dart';

// The meaning of a pill. Each tone has one background and text color.
enum StatusTone { success, warning, info, error, neutral }

// Background color of a tone.
Color toneFill(StatusTone tone) {
  if (tone == StatusTone.success) {
    return AppColors.successFill;
  } else if (tone == StatusTone.warning) {
    return AppColors.warningFill;
  } else if (tone == StatusTone.info) {
    return AppColors.infoFill;
  } else if (tone == StatusTone.error) {
    return AppColors.errorFill;
  }
  return AppColors.background;
}

// Text color of a tone.
Color toneText(StatusTone tone) {
  if (tone == StatusTone.success) {
    return AppColors.successText;
  } else if (tone == StatusTone.warning) {
    return AppColors.warningText;
  } else if (tone == StatusTone.info) {
    return AppColors.infoText;
  } else if (tone == StatusTone.error) {
    return AppColors.errorText;
  }
  return AppColors.textSecondary;
}

// A small colored pill. The default size is used for status on course cards;
// large: true is used for marks, CLO and difficulty tags.
//
// Used in: course cards, question cards, course details, handover history,
// submission result and CLO labels.
class StatusBadge extends StatelessWidget {
  const StatusBadge({
    super.key,
    required this.label,
    required this.tone,
    this.large = false,
  });

  final String label;
  final StatusTone tone;
  final bool large;

  @override
  Widget build(BuildContext context) {
    TextStyle style = AppTextStyles.badge;
    if (large) {
      style = AppTextStyles.label;
    }
    return Container(
      padding: const EdgeInsets.symmetric(
        horizontal: AppSpacing.md,
        vertical: AppSpacing.xxs,
      ),
      decoration: BoxDecoration(
        color: toneFill(tone),
        borderRadius: BorderRadius.circular(AppRadius.pill),
      ),
      child: Text(label, style: style.copyWith(color: toneText(tone))),
    );
  }
}
