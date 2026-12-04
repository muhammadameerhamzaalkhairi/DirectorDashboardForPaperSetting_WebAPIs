import 'package:material_ui/material_ui.dart';

import '../../theme/app_colors.dart';
import '../../theme/app_dimensions.dart';
import '../../theme/app_typography.dart';
import '../shared/circle_icon_button.dart';
import '../shared/grip_handle.dart';

// The sideways strip of questions ("Q1 • 10") with an add button. The grip
// moves a question left or right.
//
// Used in: teacher paper workspace and question editor.
class QuestionChipStrip extends StatelessWidget {
  const QuestionChipStrip({
    super.key,
    required this.labels,
    required this.selectedIndex,
    required this.onSelected,
    this.onMove,
    this.onAdd,
  });

  final List<String> labels;
  final int selectedIndex;
  final ValueChanged<int> onSelected;
  // Called with the old and new position. Null hides the grips.
  final void Function(int from, int to)? onMove;
  // Null hides the add button.
  final VoidCallback? onAdd;

  @override
  Widget build(BuildContext context) {
    final List<Widget> chips = [];
    for (int index = 0; index < labels.length; index++) {
      chips.add(_chip(index));
    }
    final List<Widget> row = [
      Expanded(
        child: SingleChildScrollView(
          scrollDirection: Axis.horizontal,
          child: Row(children: chips),
        ),
      ),
    ];
    if (onAdd != null) {
      row.add(const SizedBox(width: AppSpacing.xs));
      row.add(
        CircleIconButton(
          icon: Icons.add,
          tooltip: 'Add question',
          onPressed: onAdd,
        ),
      );
    }
    return Row(children: row);
  }

  Widget _chip(int index) {
    final bool selected = index == selectedIndex;
    Color fill = AppColors.surface;
    Color text = AppColors.textPrimary;
    Color outline = AppColors.borderChip;
    if (selected) {
      fill = AppColors.successFill;
      text = AppColors.primary;
      outline = AppColors.primary;
    }

    final List<Widget> row = [];
    final void Function(int from, int to)? move = onMove;
    if (move != null) {
      VoidCallback? earlier;
      if (index > 0) {
        earlier = () {
          move(index, index - 1);
        };
      }
      VoidCallback? later;
      if (index < labels.length - 1) {
        later = () {
          move(index, index + 1);
        };
      }
      row.add(
        GripHandle(
          horizontal: true,
          onMoveEarlier: earlier,
          onMoveLater: later,
        ),
      );
    }
    row.add(
      Expanded(
        child: InkWell(
          onTap: () {
            onSelected(index);
          },
          child: Center(
            child: Text(
              labels[index],
              overflow: TextOverflow.ellipsis,
              style: AppTextStyles.chip.copyWith(color: text),
            ),
          ),
        ),
      ),
    );

    return Container(
      width: AppSizes.questionChip,
      height: AppSizes.filterChip,
      margin: const EdgeInsets.only(right: AppSpacing.xs),
      padding: const EdgeInsets.symmetric(horizontal: AppSpacing.xxs),
      decoration: BoxDecoration(
        color: fill,
        borderRadius: BorderRadius.circular(AppRadius.pill),
        border: Border.all(color: outline),
      ),
      child: Row(children: row),
    );
  }
}

// Previous / next arrows with "Question 2 of 5".
//
// Used in: teacher paper workspace and question editor.
class QuestionPager extends StatelessWidget {
  const QuestionPager({
    super.key,
    required this.label,
    required this.onPrevious,
    required this.onNext,
  });

  final String label;
  // Null disables the arrow at either end.
  final VoidCallback? onPrevious;
  final VoidCallback? onNext;

  @override
  Widget build(BuildContext context) {
    return Row(
      mainAxisAlignment: MainAxisAlignment.spaceBetween,
      children: [
        IconButton(
          tooltip: 'Previous question',
          onPressed: onPrevious,
          icon: const Icon(Icons.chevron_left),
        ),
        Text(label, style: AppTextStyles.button),
        IconButton(
          tooltip: 'Next question',
          onPressed: onNext,
          icon: const Icon(Icons.chevron_right),
        ),
      ],
    );
  }
}
