import 'package:material_ui/material_ui.dart';

import '../../theme/app_colors.dart';
import '../../theme/app_dimensions.dart';

// Messages pinned just above a footer button, so they are seen however far
// the page is scrolled.
//
// Used in: question editor.
class FooterMessages extends StatelessWidget {
  const FooterMessages({super.key, required this.children});

  final List<Widget> children;

  @override
  Widget build(BuildContext context) {
    if (children.isEmpty) {
      return const SizedBox();
    }
    final List<Widget> column = [];
    for (final Widget child in children) {
      if (column.isNotEmpty) {
        column.add(const SizedBox(height: AppSpacing.xs));
      }
      column.add(child);
    }
    return Container(
      color: AppColors.surface,
      padding: const EdgeInsets.fromLTRB(
        AppSpacing.screen,
        AppSpacing.md,
        AppSpacing.screen,
        0,
      ),
      child: Column(mainAxisSize: MainAxisSize.min, children: column),
    );
  }
}
