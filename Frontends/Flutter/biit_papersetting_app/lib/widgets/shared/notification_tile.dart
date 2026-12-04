import 'package:material_ui/material_ui.dart';

import '../../theme/app_colors.dart';
import '../../theme/app_dimensions.dart';
import '../../theme/app_typography.dart';

// The underlined group title: "TODAY", "YESTERDAY", "EARLIER".
//
// Used in: notifications of every role.
class NotificationGroupHeading extends StatelessWidget {
  const NotificationGroupHeading({super.key, required this.label});

  final String label;

  @override
  Widget build(BuildContext context) {
    return Padding(
      padding: const EdgeInsets.symmetric(vertical: AppSpacing.md),
      child: Text(
        label.toUpperCase(),
        style: AppTextStyles.label.copyWith(
          color: AppColors.textSecondary,
          decoration: TextDecoration.underline,
        ),
      ),
    );
  }
}

// One notification. Unread ones have a green dot and darker text.
//
// Used in: notifications of every role.
class NotificationTile extends StatelessWidget {
  const NotificationTile({
    super.key,
    required this.title,
    required this.message,
    required this.timeLabel,
    required this.unread,
    required this.onTap,
  });

  final String title;
  final String message;
  final String timeLabel;
  final bool unread;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    Color dot = Colors.transparent;
    Color heading = AppColors.textSecondary;
    if (unread) {
      dot = AppColors.primary;
      heading = AppColors.textPrimary;
    }
    return InkWell(
      onTap: onTap,
      child: Container(
        padding: const EdgeInsets.symmetric(vertical: AppSpacing.md),
        decoration: const BoxDecoration(
          border: Border(bottom: BorderSide(color: AppColors.border)),
        ),
        child: Row(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Container(
              width: AppSpacing.xs,
              height: AppSpacing.xs,
              margin: const EdgeInsets.only(
                top: AppSpacing.xs,
                right: AppSpacing.sm,
              ),
              decoration: BoxDecoration(color: dot, shape: BoxShape.circle),
            ),
            Expanded(
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Text(
                    title,
                    style: AppTextStyles.fieldLabel.copyWith(
                      color: heading,
                      fontWeight: FontWeight.w700,
                    ),
                  ),
                  const SizedBox(height: AppSpacing.xxs),
                  Text(
                    message,
                    style: AppTextStyles.bodySmall.copyWith(
                      color: AppColors.textSecondary,
                    ),
                  ),
                ],
              ),
            ),
            const SizedBox(width: AppSpacing.xs),
            Text(timeLabel, style: AppTextStyles.caption),
          ],
        ),
      ),
    );
  }
}
