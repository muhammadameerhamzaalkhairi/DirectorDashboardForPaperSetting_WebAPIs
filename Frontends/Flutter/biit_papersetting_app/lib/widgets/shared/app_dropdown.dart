import 'package:material_ui/material_ui.dart';

import '../../theme/app_colors.dart';
import '../../theme/app_dimensions.dart';
import '../../theme/app_typography.dart';

// One choice of a dropdown: the value kept by the code and the text shown.
class DropdownOption<T> {
  const DropdownOption(this.value, this.label);

  final T value;
  final String label;
}

// A labelled dropdown. It is disabled when onChanged is null, and says
// "No options available" when the list is empty.
//
// Used in: session settings, setter assignment, handover, question editor,
// question assignment and the topic section picker.
class AppDropdown<T> extends StatelessWidget {
  const AppDropdown({
    super.key,
    required this.options,
    required this.value,
    required this.onChanged,
    this.label,
    this.hint = '-- Select --',
    this.errorText,
  });

  final List<DropdownOption<T>> options;
  final T? value;
  final ValueChanged<T?>? onChanged;
  final String? label;
  final String hint;
  final String? errorText;

  @override
  Widget build(BuildContext context) {
    final List<DropdownMenuItem<T>> items = [];
    for (final DropdownOption<T> option in options) {
      items.add(
        DropdownMenuItem<T>(
          value: option.value,
          child: Text(option.label, overflow: TextOverflow.ellipsis),
        ),
      );
    }

    String shownHint = hint;
    ValueChanged<T?>? action = onChanged;
    if (options.isEmpty) {
      shownHint = 'No options available';
      action = null;
    }

    Color outline = AppColors.borderInput;
    if (errorText != null) {
      outline = AppColors.errorText;
    }
    Color fill = AppColors.surface;
    if (action == null) {
      fill = AppColors.background;
    }
    final TextStyle hintStyle = AppTextStyles.buttonSmall.copyWith(
      color: AppColors.textDropdown,
    );

    final List<Widget> column = [];
    final String? title = label;
    if (title != null) {
      column.add(Text(title, style: AppTextStyles.label));
      column.add(const SizedBox(height: AppSpacing.xxs));
    }
    column.add(
      Container(
        height: AppSizes.fieldCompact,
        padding: const EdgeInsets.symmetric(horizontal: AppSpacing.md),
        decoration: BoxDecoration(
          color: fill,
          borderRadius: BorderRadius.circular(AppRadius.input),
          border: Border.all(color: outline),
        ),
        child: DropdownButton<T>(
          items: items,
          value: value,
          onChanged: action,
          isExpanded: true,
          underline: const SizedBox(),
          icon: const Icon(Icons.keyboard_arrow_down, size: AppSizes.icon),
          style: AppTextStyles.buttonSmall.copyWith(
            color: AppColors.textPrimary,
          ),
          hint: Text(
            shownHint,
            overflow: TextOverflow.ellipsis,
            style: hintStyle,
          ),
          disabledHint: Text(
            _selectedLabel() ?? shownHint,
            overflow: TextOverflow.ellipsis,
            style: hintStyle,
          ),
        ),
      ),
    );
    final String? error = errorText;
    if (error != null) {
      column.add(const SizedBox(height: AppSpacing.xxs));
      column.add(
        Text(
          error,
          style: AppTextStyles.caption.copyWith(color: AppColors.errorText),
        ),
      );
    }

    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      mainAxisSize: MainAxisSize.min,
      children: column,
    );
  }

  // Text of the current value, so a locked dropdown still shows it.
  String? _selectedLabel() {
    for (final DropdownOption<T> option in options) {
      if (option.value == value) {
        return option.label;
      }
    }
    return null;
  }
}
