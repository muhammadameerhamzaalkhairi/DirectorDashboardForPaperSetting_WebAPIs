import 'package:material_ui/material_ui.dart';

import '../../theme/app_colors.dart';
import '../../theme/app_dimensions.dart';
import '../../theme/app_typography.dart';
import 'status_badge.dart';

// A course or paper in a list. Tapping it expands the card and shows the
// actions below a line. The screen keeps which card is expanded.
//
// Used in: Data Cell, Teacher, HOD, Director and Acting Director homes,
// archived papers, assign paper and CLO rules.
class CourseCard extends StatelessWidget {
  const CourseCard({
    super.key,
    required this.code,
    required this.title,
    required this.expanded,
    required this.onTap,
    this.badgeLabel,
    this.badgeTone = StatusTone.neutral,
    this.detailLabel,
    this.detail,
    this.actions,
  });

  final String code;
  final String title;
  final bool expanded;
  final VoidCallback onTap;
  final String? badgeLabel;
  final StatusTone badgeTone;
  // Optional third line, for example "Submitted by" + "Dr. Munir".
  final String? detailLabel;
  final String? detail;
  // Content shown when expanded.
  final Widget? actions;

  @override
  Widget build(BuildContext context) {
    Color outline = AppColors.border;
    double outlineWidth = 1;
    IconData bullet = Icons.radio_button_unchecked;
    Color bulletColor = AppColors.borderControl;
    IconData arrow = Icons.keyboard_arrow_down;
    if (expanded) {
      outline = AppColors.primary;
      outlineWidth = 2;
      bullet = Icons.radio_button_checked;
      bulletColor = AppColors.primary;
      arrow = Icons.keyboard_arrow_up;
    }

    // ---------- Code, title and optional detail line ----------
    final List<Widget> texts = [
      Text(code, style: AppTextStyles.label),
      Text(title, style: AppTextStyles.sectionTitle),
    ];
    final String? line = detail;
    if (line != null) {
      String lead = '';
      if (detailLabel != null) {
        lead = '$detailLabel ';
      }
      texts.add(
        RichText(
          text: TextSpan(
            style: AppTextStyles.bodySmall.copyWith(color: AppColors.textMuted),
            children: [
              TextSpan(
                text: lead,
                style: const TextStyle(fontWeight: FontWeight.w700),
              ),
              TextSpan(text: line),
            ],
          ),
        ),
      );
    }

    // ---------- Badge above the expand arrow ----------
    final List<Widget> side = [];
    final String? badge = badgeLabel;
    if (badge != null) {
      side.add(StatusBadge(label: badge, tone: badgeTone));
      side.add(const SizedBox(height: AppSpacing.md));
    }
    side.add(Icon(arrow, size: AppSizes.icon, color: AppColors.primary));

    final List<Widget> body = [
      InkWell(
        onTap: onTap,
        child: Row(
          children: [
            Icon(bullet, size: AppSizes.icon, color: bulletColor),
            const SizedBox(width: AppSpacing.sm),
            Expanded(
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: texts,
              ),
            ),
            Column(crossAxisAlignment: CrossAxisAlignment.end, children: side),
          ],
        ),
      ),
    ];
    final Widget? content = actions;
    if (expanded && content != null) {
      body.add(const Divider(height: AppSpacing.lg));
      body.add(content);
    }

    return Container(
      margin: const EdgeInsets.only(bottom: AppSpacing.md),
      child: Card(
        shape: RoundedRectangleBorder(
          borderRadius: BorderRadius.circular(AppRadius.lg),
          side: BorderSide(color: outline, width: outlineWidth),
        ),
        child: Padding(
          padding: const EdgeInsets.all(AppSpacing.md),
          child: Column(children: body),
        ),
      ),
    );
  }
}
