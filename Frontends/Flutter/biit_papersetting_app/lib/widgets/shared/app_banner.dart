import 'package:material_ui/material_ui.dart';

import '../../theme/app_colors.dart';
import '../../theme/app_dimensions.dart';
import '../../theme/app_typography.dart';

// The meaning of a message banner.
enum BannerTone { success, caution, error, info }

// A colored message box inside a screen, sheet or dialog.
//
// Used in: import preview ("Successfully imported"), course details
// ("Waiting for 1 teacher"), form server errors and locked notices.
class AppBanner extends StatelessWidget {
  const AppBanner({super.key, required this.message, required this.tone});

  final String message;
  final BannerTone tone;

  @override
  Widget build(BuildContext context) {
    Color fill = AppColors.infoFill;
    Color text = AppColors.infoText;
    IconData icon = Icons.info_outline;
    if (tone == BannerTone.success) {
      fill = AppColors.successFill;
      text = AppColors.successText;
      icon = Icons.check_circle_outline;
    } else if (tone == BannerTone.caution) {
      fill = AppColors.cautionFill;
      text = AppColors.cautionText;
      icon = Icons.warning_amber_rounded;
    } else if (tone == BannerTone.error) {
      fill = AppColors.errorFill;
      text = AppColors.errorText;
      icon = Icons.error_outline;
    }
    return Container(
      width: double.infinity,
      padding: const EdgeInsets.all(AppSpacing.md),
      decoration: BoxDecoration(
        color: fill,
        borderRadius: BorderRadius.circular(AppRadius.md),
        border: Border.all(color: text.withValues(alpha: 0.4)),
      ),
      child: Row(
        children: [
          Icon(icon, size: AppSizes.icon, color: text),
          const SizedBox(width: AppSpacing.md),
          Expanded(
            child: Text(
              message,
              style: AppTextStyles.buttonSmall.copyWith(color: text),
            ),
          ),
        ],
      ),
    );
  }
}
