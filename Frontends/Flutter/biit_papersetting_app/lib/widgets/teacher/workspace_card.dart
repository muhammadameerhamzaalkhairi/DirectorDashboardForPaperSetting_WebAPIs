import 'package:material_ui/material_ui.dart';

import '../../theme/app_dimensions.dart';
import '../../theme/app_typography.dart';
import '../shared/section_card.dart';
import '../shared/segment_tabs.dart';

// The white card of the paper workspace: the two tabs, the marks line, the
// question strip, the shown question and the arrows.
//
// Used in: teacher paper workspace.
class WorkspaceCard extends StatelessWidget {
  const WorkspaceCard({
    super.key,
    required this.tabIndex,
    required this.onTab,
    required this.summary,
    required this.strip,
    required this.child,
    this.pager,
  });

  final int tabIndex;
  final ValueChanged<int> onTab;
  // For example "3 questions · 10/60 marks".
  final String summary;
  final Widget strip;
  final Widget child;
  final Widget? pager;

  @override
  Widget build(BuildContext context) {
    final List<Widget> column = [
      UnderlineTabs(
        labels: const ['Full Paper', 'Extra Questions'],
        selectedIndex: tabIndex,
        onSelected: onTab,
      ),
      const SizedBox(height: AppSpacing.md),
      Text(summary, style: AppTextStyles.caption),
      const SizedBox(height: AppSpacing.xs),
      strip,
      const SizedBox(height: AppSpacing.md),
      child,
    ];
    final Widget? arrows = pager;
    if (arrows != null) {
      column.add(const SizedBox(height: AppSpacing.xs));
      column.add(arrows);
    }
    return SectionCard(
      padding: const EdgeInsets.all(AppSpacing.md),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: column,
      ),
    );
  }
}
