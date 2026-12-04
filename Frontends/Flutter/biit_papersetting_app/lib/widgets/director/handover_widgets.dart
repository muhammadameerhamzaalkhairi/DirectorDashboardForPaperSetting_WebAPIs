import 'package:material_ui/material_ui.dart';

import '../../theme/app_colors.dart';
import '../../theme/app_dimensions.dart';
import '../../theme/app_typography.dart';
import '../shared/app_button.dart';
import '../shared/section_card.dart';
import '../shared/status_badge.dart';

// Shown when nobody is acting for the Director.
//
// Used in: Director "Role Handover".
class NoHandoverCard extends StatelessWidget {
  const NoHandoverCard({super.key, required this.onStart});

  final VoidCallback onStart;

  @override
  Widget build(BuildContext context) {
    return SectionCard(
      child: Column(
        children: [
          const Icon(
            Icons.swap_horiz,
            size: AppSizes.avatar,
            color: AppColors.gripDot,
          ),
          const SizedBox(height: AppSpacing.xs),
          const Text('No Active Handover', style: AppTextStyles.sectionTitle),
          const SizedBox(height: AppSpacing.xxs),
          const Text(
            'Hand over your role while you are away.',
            textAlign: TextAlign.center,
            style: AppTextStyles.bodySmall,
          ),
          const SizedBox(height: AppSpacing.lg),
          AppButton(label: 'Role Handover', expand: true, onPressed: onStart),
        ],
      ),
    );
  }
}

// The green card of a running handover.
//
// Used in: Director "Role Handover".
class ActiveHandoverCard extends StatelessWidget {
  const ActiveHandoverCard({
    super.key,
    required this.replacementName,
    required this.untilLabel,
    required this.onEnd,
    this.busy = false,
  });

  final String replacementName;
  // For example "Until 15 Oct 2026".
  final String untilLabel;
  final VoidCallback onEnd;
  final bool busy;

  @override
  Widget build(BuildContext context) {
    return Container(
      width: double.infinity,
      padding: const EdgeInsets.all(AppSpacing.lg),
      decoration: BoxDecoration(
        color: AppColors.primary,
        borderRadius: BorderRadius.circular(AppRadius.lg),
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Text(
            'ACTIVE HANDOVER',
            style: AppTextStyles.label.copyWith(color: AppColors.onPrimarySoft),
          ),
          const SizedBox(height: AppSpacing.xs),
          Text(
            replacementName,
            style: AppTextStyles.screenTitle.copyWith(
              color: AppColors.onPrimary,
            ),
          ),
          Text(
            untilLabel,
            style: AppTextStyles.bodySmall.copyWith(
              color: AppColors.onPrimarySoft,
            ),
          ),
          const SizedBox(height: AppSpacing.lg),
          AppButton(
            label: 'End Active Handover',
            variant: AppButtonVariant.dangerSoft,
            expand: true,
            busy: busy,
            onPressed: onEnd,
          ),
        ],
      ),
    );
  }
}

// One finished or cancelled handover.
//
// Used in: Director "Role Handover" under "Previous Handovers".
class HandoverHistoryRow extends StatelessWidget {
  const HandoverHistoryRow({
    super.key,
    required this.name,
    required this.periodLabel,
    this.statusLabel = 'Completed',
    this.statusTone = StatusTone.success,
  });

  final String name;
  final String periodLabel;
  final String statusLabel;
  final StatusTone statusTone;

  @override
  Widget build(BuildContext context) {
    return Padding(
      padding: const EdgeInsets.only(bottom: AppSpacing.md),
      child: SectionCard(
        padding: const EdgeInsets.all(AppSpacing.md),
        child: Row(
          children: [
            Expanded(
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Text(name, style: AppTextStyles.button),
                  Text(periodLabel, style: AppTextStyles.caption),
                ],
              ),
            ),
            StatusBadge(label: statusLabel, tone: statusTone),
          ],
        ),
      ),
    );
  }
}
