import 'package:material_ui/material_ui.dart';

import '../../theme/app_colors.dart';
import '../../theme/app_dimensions.dart';
import '../../theme/app_typography.dart';
import '../shared/app_button.dart';
import '../shared/clo_multi_select.dart';

// The proposed CLOs of a course with "Request Changes" and "Approved".
// A null callback shows that button disabled.
//
// Used in: HOD "CLO Rules" (inside the expanded course card).
class CloRuleList extends StatelessWidget {
  const CloRuleList({
    super.key,
    required this.clos,
    required this.onApprove,
    required this.onRequestChanges,
    this.showActions = true,
    this.busy = false,
    this.note,
  });

  final List<CloOption> clos;
  final VoidCallback? onApprove;
  final VoidCallback? onRequestChanges;
  // False for rules that are already approved.
  final bool showActions;
  final bool busy;
  // Small line under the list, for example what "Request Changes" does.
  final String? note;

  @override
  Widget build(BuildContext context) {
    final List<Widget> column = [];
    for (final CloOption clo in clos) {
      column.add(
        Container(
          width: double.infinity,
          margin: const EdgeInsets.only(bottom: AppSpacing.md),
          padding: const EdgeInsets.all(AppSpacing.md),
          decoration: BoxDecoration(
            borderRadius: BorderRadius.circular(AppRadius.md),
            border: Border.all(color: AppColors.borderInput),
          ),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Text(
                clo.code,
                style: AppTextStyles.label.copyWith(color: AppColors.primary),
              ),
              const SizedBox(height: AppSpacing.xxs),
              Text(clo.statement, style: AppTextStyles.body),
            ],
          ),
        ),
      );
    }
    if (clos.isEmpty) {
      column.add(
        const Text(
          'No CLOs have been proposed yet.',
          style: AppTextStyles.bodySmall,
        ),
      );
    }
    final String? small = note;
    if (small != null) {
      column.add(Text(small, style: AppTextStyles.caption));
      column.add(const SizedBox(height: AppSpacing.xs));
    }
    if (showActions) {
      column.add(const SizedBox(height: AppSpacing.xs));
      column.add(
        Row(
          children: [
            Expanded(
              child: AppButton(
                label: 'Request Changes',
                variant: AppButtonVariant.danger,
                size: AppButtonSize.medium,
                expand: true,
                onPressed: onRequestChanges,
              ),
            ),
            const SizedBox(width: AppSpacing.md),
            Expanded(
              child: AppButton(
                label: 'Approved',
                size: AppButtonSize.medium,
                expand: true,
                busy: busy,
                onPressed: onApprove,
              ),
            ),
          ],
        ),
      );
    }
    return Column(mainAxisSize: MainAxisSize.min, children: column);
  }
}
