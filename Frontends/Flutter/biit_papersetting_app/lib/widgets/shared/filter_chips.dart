import 'package:material_ui/material_ui.dart';

import '../../theme/app_colors.dart';
import '../../theme/app_dimensions.dart';
import '../../theme/app_typography.dart';

// One filter: its text and an optional number of matching items.
class FilterOption {
  const FilterOption(this.label, {this.count});

  final String label;
  final int? count;
}

// A row of filter pills that scrolls sideways.
//
// Used in: all home lists, archive, assign, CLO rules and courses.
class FilterChipBar extends StatelessWidget {
  const FilterChipBar({
    super.key,
    required this.options,
    required this.selectedIndex,
    required this.onSelected,
  });

  final List<FilterOption> options;
  final int selectedIndex;
  final ValueChanged<int> onSelected;

  @override
  Widget build(BuildContext context) {
    final List<Widget> chips = [];
    for (int index = 0; index < options.length; index++) {
      chips.add(
        Padding(
          padding: const EdgeInsets.only(right: AppSpacing.xs),
          child: _chip(options[index], index),
        ),
      );
    }
    return SingleChildScrollView(
      scrollDirection: Axis.horizontal,
      child: Row(children: chips),
    );
  }

  Widget _chip(FilterOption option, int index) {
    final bool selected = index == selectedIndex;
    Color fill = AppColors.surface;
    Color outline = AppColors.borderChip;
    Color text = AppColors.textPrimary;
    Color countFill = AppColors.background;
    if (selected) {
      fill = AppColors.primary;
      outline = AppColors.primary;
      text = AppColors.onPrimary;
      countFill = AppColors.onPrimaryBorder;
    }

    final List<Widget> row = [
      Text(option.label, style: AppTextStyles.chip.copyWith(color: text)),
    ];
    final int? count = option.count;
    if (count != null) {
      row.add(const SizedBox(width: AppSpacing.xs));
      row.add(
        Container(
          width: AppSpacing.xxl,
          height: AppSpacing.xxl,
          alignment: Alignment.center,
          decoration: BoxDecoration(color: countFill, shape: BoxShape.circle),
          child: Text(
            '$count',
            style: AppTextStyles.chip.copyWith(color: text),
          ),
        ),
      );
    }

    return InkWell(
      borderRadius: BorderRadius.circular(AppRadius.pill),
      onTap: () {
        onSelected(index);
      },
      child: Container(
        height: AppSizes.filterChip,
        padding: const EdgeInsets.symmetric(horizontal: AppSpacing.md),
        decoration: BoxDecoration(
          color: fill,
          borderRadius: BorderRadius.circular(AppRadius.pill),
          border: Border.all(color: outline),
        ),
        child: Row(mainAxisSize: MainAxisSize.min, children: row),
      ),
    );
  }
}

// A pill dropdown such as "Session" or "Exam Type". Choosing the first row
// ("All") sends null.
//
// Used in: archived papers.
class FilterDropdownChip extends StatelessWidget {
  const FilterDropdownChip({
    super.key,
    required this.label,
    required this.values,
    required this.selected,
    required this.onChanged,
  });

  final String label;
  final List<String> values;
  final String? selected;
  final ValueChanged<String?> onChanged;

  @override
  Widget build(BuildContext context) {
    final List<DropdownMenuItem<String?>> items = [
      DropdownMenuItem<String?>(value: null, child: Text('$label: All')),
    ];
    for (final String value in values) {
      items.add(DropdownMenuItem<String?>(value: value, child: Text(value)));
    }
    return Container(
      height: AppSizes.buttonSmall,
      padding: const EdgeInsets.symmetric(horizontal: AppSpacing.md),
      decoration: BoxDecoration(
        color: AppColors.surface,
        borderRadius: BorderRadius.circular(AppRadius.pill),
        border: Border.all(color: AppColors.border),
      ),
      child: Row(
        mainAxisSize: MainAxisSize.min,
        children: [
          DropdownButton<String?>(
            items: items,
            value: selected,
            onChanged: onChanged,
            underline: const SizedBox(),
            isDense: true,
            icon: const Icon(Icons.arrow_drop_down, size: AppSizes.iconSmall),
            style: AppTextStyles.buttonSmall.copyWith(
              color: AppColors.textSecondary,
              fontWeight: FontWeight.w500,
            ),
            hint: Text(label, style: AppTextStyles.caption),
            // The closed chip shows only the filter name until a value is picked.
            selectedItemBuilder: (BuildContext context) {
              final List<Widget> shown = [Center(child: Text(label))];
              for (final String value in values) {
                shown.add(Center(child: Text(value)));
              }
              return shown;
            },
          ),
        ],
      ),
    );
  }
}
