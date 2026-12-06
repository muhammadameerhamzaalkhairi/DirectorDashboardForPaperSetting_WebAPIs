import 'package:material_ui/material_ui.dart';

import '../../services/auth_service.dart';
import '../../widgets/shared/profile_widgets.dart';
import '../../widgets/shared/role_bottom_nav.dart';
import '../../widgets/shared/role_shell.dart';
import '../shared/archived_tab.dart';
import '../shared/profile_tab.dart';
import 'director_courses_tab.dart';
import 'director_home_tab.dart';
import 'role_handover_screen.dart';

// The Director shell: Home, Archived, Courses and Profile above the bottom
// bar. With acting set, the same pages open for a teacher who received the
// Director's authority; onExit then leaves them.
class DirectorHomeScreen extends StatefulWidget {
  const DirectorHomeScreen({
    super.key,
    required this.auth,
    this.acting = false,
    this.onExit,
  });

  final AuthService auth;
  final bool acting;
  final VoidCallback? onExit;

  @override
  State<DirectorHomeScreen> createState() {
    return _DirectorHomeScreenState();
  }
}

class _DirectorHomeScreenState extends State<DirectorHomeScreen> {
  static const int _homeTab = 0;
  static const int _archivedTab = 1;
  static const int _coursesTab = 2;
  static const int _profileTab = 3;

  int _tab = _homeTab;

  void _select(int index) {
    setState(() {
      _tab = index;
    });
  }

  void _openHandover() {
    Navigator.of(context).push(
      MaterialPageRoute<void>(
        builder: (BuildContext pageContext) {
          return RoleHandoverScreen(auth: widget.auth);
        },
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    // A tab is built when it is opened, so it always shows fresh data.
    Widget body = DirectorHomeTab(
      auth: widget.auth,
      acting: widget.acting,
      onExit: widget.onExit,
      onOpenProfile: () {
        _select(_profileTab);
      },
    );
    if (_tab == _archivedTab) {
      body = ArchivedPapersTab(auth: widget.auth);
    }
    if (_tab == _coursesTab) {
      body = DirectorCoursesTab(auth: widget.auth);
    }
    if (_tab == _profileTab) {
      // Only the Director hands the role over; an Acting Director cannot.
      final List<MenuTile> extra = [];
      String title = 'Faculty Profile';
      if (!widget.acting) {
        title = 'Director Profile';
        extra.add(
          MenuTile(
            icon: Icons.swap_horiz,
            label: 'Role Handover',
            onTap: _openHandover,
          ),
        );
      }
      body = ProfileTab(auth: widget.auth, title: title, extraMenu: extra);
    }
    return RoleShell(
      tabs: RoleTabs.director,
      currentIndex: _tab,
      onSelected: _select,
      body: body,
    );
  }
}
