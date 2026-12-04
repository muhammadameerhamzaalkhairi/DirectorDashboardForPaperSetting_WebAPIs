import 'package:material_ui/material_ui.dart';

import '../../theme/app_colors.dart';
import '../../theme/app_dimensions.dart';
import '../../theme/app_typography.dart';
import 'app_button.dart';
import 'status_badge.dart';

// One "name: value" line of a summary.
class SummaryRow {
  const SummaryRow(this.label, this.value, {this.badgeTone});

  final String label;
  final String value;
  // Shows the value as a colored pill, for example the paper status.
  final StatusTone? badgeTone;
}

// A list of "name ... value" lines.
//
// Used in: result dialogs, datesheet summary and receipts.
class SummaryList extends StatelessWidget {
  const SummaryList({super.key, required this.rows});

  final List<SummaryRow> rows;

  @override
  Widget build(BuildContext context) {
    final List<Widget> lines = [];
    for (final SummaryRow row in rows) {
      Widget value = Text(
        row.value,
        textAlign: TextAlign.right,
        style: AppTextStyles.label,
      );
      final StatusTone? tone = row.badgeTone;
      if (tone != null) {
        value = Align(
          alignment: Alignment.centerRight,
          child: StatusBadge(label: row.value, tone: tone),
        );
      }
      lines.add(
        Padding(
          padding: const EdgeInsets.symmetric(vertical: AppSpacing.xs),
          child: Row(
            children: [
              Expanded(
                child: Text(
                  row.label,
                  style: AppTextStyles.bodySmall.copyWith(
                    color: AppColors.textSecondary,
                  ),
                ),
              ),
              const SizedBox(width: AppSpacing.md),
              Expanded(child: value),
            ],
          ),
        ),
      );
    }
    return Column(mainAxisSize: MainAxisSize.min, children: lines);
  }
}

// A success message with a tick, a summary and one or two buttons.
//
// Used in: "Import Successful!", "Paper Submitted!", datesheet confirmed and
// receipt recorded.
class ResultDialog extends StatelessWidget {
  const ResultDialog({
    super.key,
    required this.title,
    required this.primaryLabel,
    required this.onPrimary,
    this.message,
    this.summaryTitle,
    this.rows = const [],
    this.footnote,
    this.secondaryLabel,
    this.onSecondary,
  });

  final String title;
  final String? message;
  final String? summaryTitle;
  final List<SummaryRow> rows;
  // Italic line above the buttons.
  final String? footnote;
  final String primaryLabel;
  final VoidCallback onPrimary;
  final String? secondaryLabel;
  final VoidCallback? onSecondary;

  @override
  Widget build(BuildContext context) {
    final List<Widget> column = [
      const CircleAvatar(
        radius: AppSizes.avatarLarge / 2,
        backgroundColor: AppColors.primary,
        child: Icon(
          Icons.check,
          size: AppSizes.avatar,
          color: AppColors.onPrimary,
        ),
      ),
      const SizedBox(height: AppSpacing.xl),
      Text(
        title,
        textAlign: TextAlign.center,
        style: AppTextStyles.successTitle.copyWith(color: AppColors.primary),
      ),
    ];

    final String? text = message;
    if (text != null) {
      column.add(const SizedBox(height: AppSpacing.xs));
      column.add(
        Text(
          text,
          textAlign: TextAlign.center,
          style: AppTextStyles.body.copyWith(color: AppColors.textSecondary),
        ),
      );
    }

    if (rows.isNotEmpty) {
      final List<Widget> box = [];
      final String? heading = summaryTitle;
      if (heading != null) {
        box.add(
          Text(
            heading,
            style: AppTextStyles.button.copyWith(color: AppColors.primary),
          ),
        );
        box.add(const Divider(height: AppSpacing.xl));
      }
      box.add(SummaryList(rows: rows));
      column.add(const SizedBox(height: AppSpacing.xl));
      column.add(
        Container(
          width: double.infinity,
          padding: const EdgeInsets.all(AppSpacing.lg),
          decoration: BoxDecoration(
            color: AppColors.background,
            borderRadius: BorderRadius.circular(AppRadius.lg),
            border: Border.all(color: AppColors.border),
          ),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: box,
          ),
        ),
      );
    }

    final String? note = footnote;
    if (note != null) {
      column.add(const SizedBox(height: AppSpacing.lg));
      column.add(
        Text(note, textAlign: TextAlign.center, style: AppTextStyles.note),
      );
    }

    final String? second = secondaryLabel;
    if (second != null) {
      column.add(const SizedBox(height: AppSpacing.xxl));
      column.add(
        AppButton(
          label: second,
          variant: AppButtonVariant.outline,
          expand: true,
          onPressed: onSecondary,
        ),
      );
      column.add(const SizedBox(height: AppSpacing.md));
    } else {
      column.add(const SizedBox(height: AppSpacing.xxl));
    }
    column.add(
      AppButton(label: primaryLabel, expand: true, onPressed: onPrimary),
    );

    return Dialog(
      insetPadding: const EdgeInsets.all(AppSpacing.screen),
      shape: RoundedRectangleBorder(
        borderRadius: BorderRadius.circular(AppRadius.xl),
      ),
      child: SingleChildScrollView(
        padding: const EdgeInsets.all(AppSpacing.xxl),
        child: Column(mainAxisSize: MainAxisSize.min, children: column),
      ),
    );
  }
}
