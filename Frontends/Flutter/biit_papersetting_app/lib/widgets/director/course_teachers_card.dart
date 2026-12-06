import 'package:material_ui/material_ui.dart';

import '../../theme/app_colors.dart';
import '../../theme/app_dimensions.dart';
import '../../theme/app_typography.dart';
import '../shared/person_row.dart';
import '../shared/section_card.dart';

// A course with its code in a green circle and a Show / Hide teacher list.
//
// Used in: Director and Acting Director "Courses".
class CourseTeachersCard extends StatelessWidget {
  const CourseTeachersCard({
    super.key,
    required this.code,
    required this.title,
    required this.teacherCount,
    required this.expanded,
    required this.onToggle,
    this.teachers = const [],
  });

  final String code;
  final String title;
  // Null until the teachers have been loaded.
  final int? teacherCount;
  final bool expanded;
  final VoidCallback onToggle;
  // Names shown when expanded.
  final List<String> teachers;

  @override
  Widget build(BuildContext context) {
    String countLabel = 'Tap Show to see the teachers';
    final int? count = teacherCount;
    if (count != null) {
      countLabel = '$count teachers';
      if (count == 1) {
        countLabel = '1 teacher';
      }
    }
    String toggle = 'Show';
    IconData arrow = Icons.keyboard_arrow_down;
    if (expanded) {
      toggle = 'Hide';
      arrow = Icons.keyboard_arrow_up;
    }

    final List<Widget> column = [
      Row(
        children: [
          CircleAvatar(
            radius: AppSizes.avatarLarge / 2.8,
            backgroundColor: AppColors.primary,
            child: Text(
              code,
              style: AppTextStyles.label.copyWith(color: AppColors.onPrimary),
            ),
          ),
          const SizedBox(width: AppSpacing.md),
          Expanded(
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Text(title, style: AppTextStyles.cardTitle),
                Text(countLabel, style: AppTextStyles.caption),
              ],
            ),
          ),
          TextButton(
            onPressed: onToggle,
            child: Row(
              mainAxisSize: MainAxisSize.min,
              children: [
                Text(toggle),
                Icon(arrow, size: AppSizes.icon),
              ],
            ),
          ),
        ],
      ),
    ];
    if (expanded) {
      column.add(const Divider(height: AppSpacing.xl));
      if (teachers.isEmpty) {
        column.add(
          const Text(
            'No teachers are assigned to this course.',
            style: AppTextStyles.bodySmall,
          ),
        );
      }
      for (final String name in teachers) {
        column.add(PersonRow(name: name, framed: false));
      }
    }
    return Padding(
      padding: const EdgeInsets.only(bottom: AppSpacing.md),
      child: SectionCard(child: Column(children: column)),
    );
  }
}
