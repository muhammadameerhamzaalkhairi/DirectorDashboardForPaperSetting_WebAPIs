import 'package:material_ui/material_ui.dart';

import '../../theme/app_dimensions.dart';
import 'role_bottom_nav.dart';

// The frame of a role: the current tab above the rounded bottom bar.
//
// Used in: the main screen of every role.
class RoleShell extends StatelessWidget {
  const RoleShell({
    super.key,
    required this.tabs,
    required this.currentIndex,
    required this.onSelected,
    required this.body,
  });

  final List<NavTab> tabs;
  final int currentIndex;
  final ValueChanged<int> onSelected;
  final Widget body;

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      body: SafeArea(bottom: false, child: body),
      bottomNavigationBar: SafeArea(
        child: Padding(
          padding: const EdgeInsets.fromLTRB(
            AppSpacing.xxs,
            0,
            AppSpacing.xxs,
            AppSpacing.screen,
          ),
          child: RoleBottomNav(
            tabs: tabs,
            currentIndex: currentIndex,
            onSelected: onSelected,
          ),
        ),
      ),
    );
  }
}
