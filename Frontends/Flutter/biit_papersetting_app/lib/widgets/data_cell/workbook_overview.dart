import 'package:material_ui/material_ui.dart';

import '../../models/workbook_preview.dart';
import '../../theme/app_colors.dart';
import '../../theme/app_dimensions.dart';
import '../../theme/app_typography.dart';
import '../shared/section_card.dart';
import '../shared/status_badge.dart';

// The "All" tab of the workbook preview: one card per sheet with its counts.
// A tap opens that sheet.
//
// Used in: workbook preview.
class WorkbookOverview extends StatelessWidget {
  const WorkbookOverview({
    super.key,
    required this.sheets,
    required this.onOpen,
  });

  final List<PreviewSheet> sheets;
  // Receives the index of the sheet in the list.
  final ValueChanged<int> onOpen;

  @override
  Widget build(BuildContext context) {
    final List<Widget> cards = [];
    for (int index = 0; index < sheets.length; index++) {
      cards.add(_card(index));
      cards.add(const SizedBox(height: AppSpacing.sm));
    }
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: cards,
    );
  }

  Widget _card(int index) {
    final PreviewSheet sheet = sheets[index];
    String noun = 'rows';
    if (sheet.rowCount == 1) {
      noun = 'row';
    }
    String counts =
        '${sheet.rowCount} $noun, ${sheet.newCount} new, '
        '${sheet.existingCount} already saved';
    if (!sheet.presentInFile) {
      counts = 'Not in the file';
    }

    String badge = 'Ready';
    StatusTone tone = StatusTone.success;
    if (sheet.errorCount > 0) {
      badge = '${sheet.errorCount} to fix';
      tone = StatusTone.error;
    } else if (sheet.warningCount > 0) {
      badge = '${sheet.warningCount} with notes';
      tone = StatusTone.warning;
    } else if (!sheet.presentInFile) {
      badge = 'Missing';
      tone = StatusTone.neutral;
    } else if (sheet.rowCount == 0) {
      badge = 'No rows';
      tone = StatusTone.neutral;
    }

    return SectionCard(
      outline: AppColors.border,
      shadow: false,
      padding: EdgeInsets.zero,
      child: InkWell(
        onTap: () {
          onOpen(index);
        },
        child: Padding(
          padding: const EdgeInsets.all(AppSpacing.md),
          child: Row(
            children: [
              Expanded(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(sheet.name, style: AppTextStyles.cardTitle),
                    Text(
                      counts,
                      style: AppTextStyles.bodySmall.copyWith(
                        color: AppColors.textMuted,
                      ),
                    ),
                  ],
                ),
              ),
              const SizedBox(width: AppSpacing.sm),
              StatusBadge(label: badge, tone: tone),
              const Icon(
                Icons.chevron_right,
                size: AppSizes.icon,
                color: AppColors.primary,
              ),
            ],
          ),
        ),
      ),
    );
  }
}
