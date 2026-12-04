import 'package:material_ui/material_ui.dart';

import '../../theme/app_colors.dart';
import '../../theme/app_dimensions.dart';
import '../../theme/app_typography.dart';
import '../shared/app_banner.dart';
import '../shared/app_button.dart';
import '../shared/bottom_sheet_frame.dart';
import '../shared/state_views.dart';

// One rule checked before submitting.
class ChecklistItem {
  const ChecklistItem(this.label, {required this.passed, this.detail});

  final String label;
  final bool passed;
  final String? detail;
}

// The rules a paper must pass before it can be submitted. "Submit Paper" is
// enabled only when every rule passes and the result is not stale.
//
// Used in: teacher paper submission.
class SubmissionChecklistSheet extends StatelessWidget {
  const SubmissionChecklistSheet({
    super.key,
    required this.items,
    required this.onSubmit,
    required this.onRecheck,
    this.stale = false,
    this.loading = false,
    this.submitting = false,
    this.errorMessage,
    this.onSimilarity,
  });

  final List<ChecklistItem> items;
  final VoidCallback onSubmit;
  final VoidCallback onRecheck;
  // True when the paper changed after the check.
  final bool stale;
  final bool loading;
  final bool submitting;
  final String? errorMessage;
  // Opens the similarity report.
  final VoidCallback? onSimilarity;

  @override
  Widget build(BuildContext context) {
    bool allPassed = true;
    for (final ChecklistItem item in items) {
      if (!item.passed) {
        allPassed = false;
      }
    }
    final List<Widget> children = [];
    if (stale) {
      children.add(
        const AppBanner(
          message: 'The paper changed. Check it again before submitting.',
          tone: BannerTone.caution,
        ),
      );
      children.add(const SizedBox(height: AppSpacing.md));
    }
    final String? problem = errorMessage;
    if (problem != null) {
      children.add(AppBanner(message: problem, tone: BannerTone.error));
      children.add(const SizedBox(height: AppSpacing.md));
    }
    if (loading) {
      children.add(const LoadingView(message: 'Checking the paper...'));
    }
    for (final ChecklistItem item in items) {
      children.add(_row(item));
    }
    final VoidCallback? similarity = onSimilarity;
    if (similarity != null) {
      children.add(
        AppButton(
          label: 'Similarity Report',
          icon: Icons.compare_arrows,
          variant: AppButtonVariant.outline,
          size: AppButtonSize.medium,
          expand: true,
          onPressed: similarity,
        ),
      );
    }

    String label = 'Submit Paper';
    VoidCallback? action = onSubmit;
    if (!allPassed || loading || items.isEmpty) {
      action = null;
    }
    if (stale) {
      label = 'Check Again';
      action = onRecheck;
    }
    return BottomSheetFrame(
      title: 'Submission Checklist',
      footer: AppButton(
        label: label,
        expand: true,
        busy: submitting,
        onPressed: action,
      ),
      children: children,
    );
  }

  Widget _row(ChecklistItem item) {
    IconData icon = Icons.cancel;
    Color color = AppColors.errorText;
    if (item.passed) {
      icon = Icons.check_circle;
      color = AppColors.successText;
    }
    final List<Widget> texts = [Text(item.label, style: AppTextStyles.button)];
    final String? detail = item.detail;
    if (detail != null) {
      texts.add(Text(detail, style: AppTextStyles.caption));
    }
    return Padding(
      padding: const EdgeInsets.only(bottom: AppSpacing.md),
      child: Row(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Icon(icon, size: AppSizes.icon, color: color),
          const SizedBox(width: AppSpacing.md),
          Expanded(
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: texts,
            ),
          ),
        ],
      ),
    );
  }
}
