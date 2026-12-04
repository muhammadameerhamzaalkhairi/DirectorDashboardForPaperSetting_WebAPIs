import 'package:material_ui/material_ui.dart';

import '../../theme/app_dimensions.dart';
import '../../theme/app_typography.dart';
import '../shared/app_banner.dart';
import '../shared/app_button.dart';
import '../shared/result_dialog.dart';
import '../shared/section_card.dart';

// The fields detected in an uploaded datesheet, with warnings, errors and
// "Confirm & Set Current". The button is disabled while canConfirm is false.
// This card is not drawn in Figma; it follows the other cards.
//
// Used in: datesheet preview.
class DatesheetSummaryCard extends StatelessWidget {
  const DatesheetSummaryCard({
    super.key,
    required this.fields,
    required this.canConfirm,
    required this.onConfirm,
    this.warnings = const [],
    this.errors = const [],
    this.busy = false,
  });

  // For example: Session, Exam type, First exam date, Submission due.
  final List<SummaryRow> fields;
  final bool canConfirm;
  final VoidCallback onConfirm;
  final List<String> warnings;
  final List<String> errors;
  final bool busy;

  @override
  Widget build(BuildContext context) {
    final List<Widget> column = [
      const Text('Detected datesheet', style: AppTextStyles.cardTitle),
      const Divider(height: AppSpacing.xl),
      SummaryList(rows: fields),
    ];
    for (final String message in errors) {
      column.add(const SizedBox(height: AppSpacing.xs));
      column.add(AppBanner(message: message, tone: BannerTone.error));
    }
    for (final String message in warnings) {
      column.add(const SizedBox(height: AppSpacing.xs));
      column.add(AppBanner(message: message, tone: BannerTone.caution));
    }
    VoidCallback? action = onConfirm;
    if (!canConfirm) {
      action = null;
    }
    column.add(const SizedBox(height: AppSpacing.lg));
    column.add(
      AppButton(
        label: 'Confirm & Set Current',
        expand: true,
        busy: busy,
        onPressed: action,
      ),
    );
    return SectionCard(
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: column,
      ),
    );
  }
}
