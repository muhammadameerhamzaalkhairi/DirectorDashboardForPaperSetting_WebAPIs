import 'package:material_ui/material_ui.dart';

import '../../theme/app_colors.dart';
import '../../theme/app_dimensions.dart';
import '../../theme/app_typography.dart';
import '../shared/app_banner.dart';
import '../shared/app_button.dart';
import '../shared/section_card.dart';

// One approved past paper in the list of a course.
//
// Used in: "Past Papers" sheet of the teacher workspace.
class ArchiveSourceCard extends StatelessWidget {
  const ArchiveSourceCard({
    super.key,
    required this.courseCode,
    required this.title,
    required this.line,
    required this.onView,
  });

  final String courseCode;
  final String title;
  // For example "3 questions • 30 marks".
  final String line;
  final VoidCallback onView;

  @override
  Widget build(BuildContext context) {
    return Padding(
      padding: const EdgeInsets.only(bottom: AppSpacing.md),
      child: SectionCard(
        outline: AppColors.border,
        shadow: false,
        child: Row(
          children: [
            Expanded(
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Text(courseCode, style: AppTextStyles.label),
                  Text(title, style: AppTextStyles.cardTitle),
                  Text(line, style: AppTextStyles.caption),
                ],
              ),
            ),
            AppButton(
              label: 'View',
              size: AppButtonSize.medium,
              onPressed: onView,
            ),
          ],
        ),
      ),
    );
  }
}

// One copied question in the Paste preview: its number and marks, problems to
// fix, and the editing fields when opened.
//
// Used in: teacher Paste preview.
class PasteQuestionCard extends StatelessWidget {
  const PasteQuestionCard({
    super.key,
    required this.title,
    required this.text,
    required this.expanded,
    required this.onToggle,
    required this.onRemove,
    this.problems = const [],
    this.note,
    this.editor = const [],
  });

  // For example "Past Q2 · 10 marks".
  final String title;
  final String text;
  final bool expanded;
  final VoidCallback onToggle;
  final VoidCallback onRemove;
  final List<String> problems;
  final String? note;
  // The editing fields, shown while expanded.
  final List<Widget> editor;

  @override
  Widget build(BuildContext context) {
    String label = 'Edit';
    if (expanded) {
      label = 'Done';
    }
    final List<Widget> column = [
      Row(
        children: [
          Expanded(child: Text(title, style: AppTextStyles.cardTitle)),
          TextLinkButton(label: label, onPressed: onToggle),
          IconButton(
            tooltip: 'Remove from selection',
            onPressed: onRemove,
            icon: const Icon(
              Icons.delete_outline,
              size: AppSizes.icon,
              color: AppColors.danger,
            ),
          ),
        ],
      ),
    ];
    if (!expanded) {
      column.add(Text(text, style: AppTextStyles.body));
    }
    final String? extra = note;
    if (extra != null) {
      column.add(const SizedBox(height: AppSpacing.xxs));
      column.add(Text(extra, style: AppTextStyles.caption));
    }
    for (final String problem in problems) {
      column.add(const SizedBox(height: AppSpacing.xs));
      column.add(AppBanner(message: problem, tone: BannerTone.caution));
    }
    if (expanded) {
      for (final Widget field in editor) {
        column.add(const SizedBox(height: AppSpacing.md));
        column.add(field);
      }
    }
    return SectionCard(
      padding: const EdgeInsets.all(AppSpacing.md),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: column,
      ),
    );
  }
}

// What pasting will do to the Full Paper, with the choice to copy the past
// paper's instructions.
//
// Used in: teacher Paste preview.
class PasteImpactCard extends StatelessWidget {
  const PasteImpactCard({
    super.key,
    required this.source,
    required this.summary,
    required this.marksLine,
    this.warning,
    this.copyInstructions = false,
    this.onCopyInstructions,
  });

  final String source;
  // For example "2 questions · 10 marks selected".
  final String summary;
  // For example "Full Paper: 15 → 25 of 25 marks".
  final String marksLine;
  final String? warning;
  final bool copyInstructions;
  // Null hides the tick box (the past paper has no instructions).
  final ValueChanged<bool>? onCopyInstructions;

  @override
  Widget build(BuildContext context) {
    final List<Widget> column = [
      Text(source, style: AppTextStyles.label),
      Text(summary, style: AppTextStyles.cardTitle),
      Text(marksLine, style: AppTextStyles.bodySmall),
    ];
    final String? text = warning;
    if (text != null) {
      column.add(const SizedBox(height: AppSpacing.xs));
      column.add(AppBanner(message: text, tone: BannerTone.caution));
    }
    final ValueChanged<bool>? choose = onCopyInstructions;
    if (choose != null) {
      column.add(
        Row(
          children: [
            Checkbox(
              value: copyInstructions,
              onChanged: (bool? value) {
                choose(value ?? false);
              },
            ),
            const Expanded(
              child: Text(
                'Also copy the paper instructions',
                style: AppTextStyles.bodySmall,
              ),
            ),
          ],
        ),
      );
    }
    return SectionCard(
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: column,
      ),
    );
  }
}
