import 'package:material_ui/material_ui.dart';

import '../../theme/app_colors.dart';
import '../../theme/app_dimensions.dart';
import '../../theme/app_typography.dart';
import '../shared/app_button.dart';
import '../shared/section_card.dart';
import '../shared/status_badge.dart';

// The header card of the paper workspace.
//
// Used in: teacher paper workspace.
class PaperInfoCard extends StatelessWidget {
  const PaperInfoCard({
    super.key,
    required this.courseCode,
    required this.statusLabel,
    required this.statusTone,
    required this.title,
    required this.examLine,
    required this.preparedBy,
    required this.deadline,
    this.collaborators,
    this.onAddQuestion,
  });

  final String courseCode;
  final String statusLabel;
  final StatusTone statusTone;
  final String title;
  // For example "Final Exam • Fall 2026 • 60 Marks".
  final String examLine;
  final String preparedBy;
  final String deadline;
  final String? collaborators;
  // Null hides the button (the paper is locked or already submitted).
  final VoidCallback? onAddQuestion;

  @override
  Widget build(BuildContext context) {
    final List<Widget> column = [
      Row(
        children: [
          Expanded(child: Text(courseCode, style: AppTextStyles.label)),
          StatusBadge(label: statusLabel, tone: statusTone),
        ],
      ),
      Text(title, style: AppTextStyles.screenTitle),
      Text(
        examLine,
        style: AppTextStyles.bodySmall.copyWith(color: AppColors.textMuted),
      ),
      const Divider(height: AppSpacing.xl),
      _line('Prepared By', preparedBy),
      _line('Deadline', deadline),
    ];
    final String? others = collaborators;
    if (others != null) {
      column.add(_line('Collaborating', others));
    }
    if (onAddQuestion != null) {
      column.add(const SizedBox(height: AppSpacing.md));
      column.add(
        AppButton(
          label: 'Add Question for Paper',
          icon: Icons.add,
          size: AppButtonSize.medium,
          expand: true,
          onPressed: onAddQuestion,
        ),
      );
    }
    return SectionCard(
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: column,
      ),
    );
  }

  Widget _line(String label, String value) {
    return Padding(
      padding: const EdgeInsets.only(bottom: AppSpacing.xxs),
      child: Row(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Expanded(
            flex: 2,
            child: Text(
              label,
              style: AppTextStyles.bodySmall.copyWith(
                color: AppColors.textSecondary,
              ),
            ),
          ),
          Expanded(flex: 3, child: Text(value, style: AppTextStyles.label)),
        ],
      ),
    );
  }
}
