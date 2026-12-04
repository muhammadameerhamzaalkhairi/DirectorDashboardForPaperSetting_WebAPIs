import 'package:material_ui/material_ui.dart';

import '../../theme/app_colors.dart';
import '../../theme/app_dimensions.dart';
import '../../theme/app_shadows.dart';

// One tab of the bottom bar.
class NavTab {
  const NavTab(this.label, this.icon);

  final String label;
  final IconData icon;
}

// The tabs of each role, in the order shown in the mockups.
class RoleTabs {
  RoleTabs._();

  static const NavTab _home = NavTab('Home', Icons.home_outlined);
  static const NavTab _archived = NavTab(
    'Archived',
    Icons.description_outlined,
  );
  static const NavTab _profile = NavTab('Profile', Icons.person_outline);

  static const List<NavTab> dataCell = [
    _home,
    NavTab('Import', Icons.upload_file_outlined),
    _profile,
  ];

  static const List<NavTab> teacher = [_home, _archived, _profile];

  // Also used by the Acting Director.
  static const List<NavTab> director = [
    _home,
    _archived,
    NavTab('Courses', Icons.book_outlined),
    _profile,
  ];

  static const List<NavTab> hod = [
    _home,
    NavTab('Assign', Icons.note_add_outlined),
    NavTab('CLO Rule', Icons.rule),
    _profile,
  ];
}

// The rounded white bottom bar.
//
// Used in: the main screen of every role, with that role's RoleTabs list.
class RoleBottomNav extends StatelessWidget {
  const RoleBottomNav({
    super.key,
    required this.tabs,
    required this.currentIndex,
    required this.onSelected,
  });

  final List<NavTab> tabs;
  final int currentIndex;
  final ValueChanged<int> onSelected;

  @override
  Widget build(BuildContext context) {
    final List<BottomNavigationBarItem> items = [];
    for (final NavTab tab in tabs) {
      items.add(
        BottomNavigationBarItem(icon: Icon(tab.icon), label: tab.label),
      );
    }

    return Container(
      clipBehavior: Clip.antiAlias,
      decoration: BoxDecoration(
        color: AppColors.surface,
        borderRadius: BorderRadius.circular(AppRadius.xl),
        border: Border.all(color: AppColors.border),
        boxShadow: AppShadows.bottomNavigation,
      ),
      child: BottomNavigationBar(
        items: items,
        currentIndex: currentIndex,
        onTap: onSelected,
      ),
    );
  }
}
