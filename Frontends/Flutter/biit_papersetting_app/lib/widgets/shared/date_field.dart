import 'package:material_ui/material_ui.dart';

import '../../theme/app_colors.dart';
import '../../theme/app_dimensions.dart';
import '../../theme/app_typography.dart';

const List<String> _months = [
  'Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', //
  'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec',
];

// Formats a date as in the mockups, for example "6 Oct 2026".
String formatDate(DateTime date) {
  return '${date.day} ${_months[date.month - 1]} ${date.year}';
}

// A box that opens the date picker.
//
// Used in: role handover (start and end date) and deadline extension.
class DateField extends StatelessWidget {
  const DateField({
    super.key,
    required this.label,
    required this.value,
    required this.firstDate,
    required this.lastDate,
    required this.onChanged,
    this.hint = 'Select date',
    this.errorText,
  });

  final String label;
  final DateTime? value;
  final DateTime firstDate;
  final DateTime lastDate;
  final ValueChanged<DateTime> onChanged;
  final String hint;
  final String? errorText;

  Future<void> _pickDate(BuildContext context) async {
    // The picker must open on a date inside the allowed range.
    DateTime start = value ?? firstDate;
    if (start.isBefore(firstDate)) {
      start = firstDate;
    }
    final DateTime? picked = await showDatePicker(
      context: context,
      initialDate: start,
      firstDate: firstDate,
      lastDate: lastDate,
    );
    if (picked != null) {
      onChanged(picked);
    }
  }

  @override
  Widget build(BuildContext context) {
    String text = hint;
    final DateTime? chosen = value;
    if (chosen != null) {
      text = formatDate(chosen);
    }
    Color outline = AppColors.border;
    if (errorText != null) {
      outline = AppColors.errorText;
    }

    final List<Widget> column = [
      Text(
        label,
        style: AppTextStyles.buttonSmall.copyWith(
          color: AppColors.textSecondary,
        ),
      ),
      const SizedBox(height: AppSpacing.xxs),
      InkWell(
        onTap: () {
          _pickDate(context);
        },
        child: Container(
          height: AppSizes.button,
          padding: const EdgeInsets.symmetric(horizontal: AppSpacing.md),
          decoration: BoxDecoration(
            color: AppColors.surface,
            borderRadius: BorderRadius.circular(AppRadius.md),
            border: Border.all(color: outline),
          ),
          child: Row(
            children: [
              Expanded(
                child: Text(
                  text,
                  overflow: TextOverflow.ellipsis,
                  style: AppTextStyles.body,
                ),
              ),
              const Icon(
                Icons.calendar_today_outlined,
                size: AppSizes.iconSmall,
                color: AppColors.primary,
              ),
            ],
          ),
        ),
      ),
    ];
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
}
