import 'package:material_ui/material_ui.dart';

import '../../theme/app_colors.dart';
import '../../theme/app_dimensions.dart';
import '../../theme/app_typography.dart';

// Underlined text tabs. The screen keeps the selected index.
//
// Used in: paper workspace, question editor, workbook preview and course
// details.
class UnderlineTabs extends StatelessWidget {
  const UnderlineTabs({
    super.key,
    required this.labels,
    required this.selectedIndex,
    required this.onSelected,
  });

  final List<String> labels;
  final int selectedIndex;
  final ValueChanged<int> onSelected;

  @override
  Widget build(BuildContext context) {
    final List<Widget> tabs = [];
    for (int index = 0; index < labels.length; index++) {
      final bool selected = index == selectedIndex;
      Color text = AppColors.textSecondary;
      Color line = Colors.transparent;
      if (selected) {
        text = AppColors.primary;
        line = AppColors.primary;
      }
      tabs.add(
        InkWell(
          onTap: () {
            onSelected(index);
          },
          child: Container(
            padding: const EdgeInsets.symmetric(
              horizontal: AppSpacing.md,
              vertical: AppSpacing.sm,
            ),
            decoration: BoxDecoration(
              border: Border(bottom: BorderSide(color: line, width: 2)),
            ),
            child: Text(
              labels[index],
              style: AppTextStyles.button.copyWith(color: text),
            ),
          ),
        ),
      );
    }
    // Many tabs (workbook sheets) scroll sideways.
    return SingleChildScrollView(
      scrollDirection: Axis.horizontal,
      child: Row(children: tabs),
    );
  }
}

// Two or more equal buttons in a rounded track; the selected one is green.
//
// Used in: the review sheet (Full Paper / Extra Questions).
class FilledToggle extends StatelessWidget {
  const FilledToggle({
    super.key,
    required this.labels,
    required this.selectedIndex,
    required this.onSelected,
  });

  final List<String> labels;
  final int selectedIndex;
  final ValueChanged<int> onSelected;

  @override
  Widget build(BuildContext context) {
    final List<Widget> parts = [];
    for (int index = 0; index < labels.length; index++) {
      final bool selected = index == selectedIndex;
      Color fill = AppColors.surface;
      Color text = AppColors.textSecondary;
      if (selected) {
        fill = AppColors.primary;
        text = AppColors.onPrimary;
      }
      parts.add(
        Expanded(
          child: InkWell(
            onTap: () {
              onSelected(index);
            },
            child: Container(
              height: AppSizes.filterChip,
              margin: const EdgeInsets.all(AppSpacing.xxs / 2),
              alignment: Alignment.center,
              decoration: BoxDecoration(
                color: fill,
                borderRadius: BorderRadius.circular(AppRadius.pill),
              ),
              child: Text(
                labels[index],
                style: AppTextStyles.button.copyWith(color: text),
              ),
            ),
          ),
        ),
      );
    }
    return Container(
      padding: const EdgeInsets.all(AppSpacing.xxs / 2),
      decoration: BoxDecoration(
        color: AppColors.segmentTrack,
        borderRadius: BorderRadius.circular(AppRadius.pill),
      ),
      child: Row(children: parts),
    );
  }
}
