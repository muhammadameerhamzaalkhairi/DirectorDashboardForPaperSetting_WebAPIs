import 'package:material_ui/material_ui.dart';

import '../../theme/app_colors.dart';
import '../../theme/app_dimensions.dart';
import '../../theme/app_typography.dart';
import 'app_avatar.dart';
import 'app_button.dart';
import 'status_badge.dart';

// A person with an optional status pill and an optional action below.
//
// Used in: course details (teachers) and courses (teacher list).
class PersonRow extends StatelessWidget {
  const PersonRow({
    super.key,
    required this.name,
    this.photo,
    this.badgeLabel,
    this.badgeTone = StatusTone.neutral,
    this.actionLabel,
    this.onAction,
    this.framed = true,
  });

  final String name;
  final ImageProvider? photo;
  final String? badgeLabel;
  final StatusTone badgeTone;
  // For example "Send Reminder". A null onAction shows it disabled.
  final String? actionLabel;
  final VoidCallback? onAction;
  // Draws a border around the row.
  final bool framed;

  @override
  Widget build(BuildContext context) {
    final List<Widget> top = [
      AppAvatar(name: name, photo: photo),
      const SizedBox(width: AppSpacing.md),
      Expanded(child: Text(name, style: AppTextStyles.button)),
    ];
    final String? badge = badgeLabel;
    if (badge != null) {
      top.add(StatusBadge(label: badge, tone: badgeTone));
    }

    final List<Widget> column = [Row(children: top)];
    final String? action = actionLabel;
    if (action != null) {
      column.add(const Divider(height: AppSpacing.lg));
      column.add(
        Align(
          alignment: Alignment.centerRight,
          child: AppButton(
            label: action,
            trailingIcon: Icons.notifications_none,
            size: AppButtonSize.small,
            pill: true,
            onPressed: onAction,
          ),
        ),
      );
    }

    if (!framed) {
      return Padding(
        padding: const EdgeInsets.symmetric(vertical: AppSpacing.xxs),
        child: Column(children: column),
      );
    }
    return Container(
      margin: const EdgeInsets.only(bottom: AppSpacing.md),
      padding: const EdgeInsets.all(AppSpacing.md),
      decoration: BoxDecoration(
        borderRadius: BorderRadius.circular(AppRadius.lg),
        border: Border.all(color: AppColors.borderInput),
      ),
      child: Column(children: column),
    );
  }
}
