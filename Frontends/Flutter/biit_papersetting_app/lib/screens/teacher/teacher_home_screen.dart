import 'package:material_ui/material_ui.dart';

import '../../services/auth_service.dart';
import '../../widgets/shared/headers.dart';
import '../../widgets/shared/role_bottom_nav.dart';
import '../../widgets/shared/role_shell.dart';
import '../../widgets/shared/state_views.dart';
import '../shared/profile_tab.dart';
import 'teacher_home_tab.dart';

// The Teacher shell: Home, Archived and Profile above the bottom bar.
class TeacherHomeScreen extends StatefulWidget {
  const TeacherHomeScreen({super.key, required this.auth});

  final AuthService auth;

  @override
  State<TeacherHomeScreen> createState() {
    return _TeacherHomeScreenState();
  }
}

class _TeacherHomeScreenState extends State<TeacherHomeScreen> {
  static const int _homeTab = 0;
  static const int _archivedTab = 1;
  static const int _profileTab = 2;

  int _tab = _homeTab;

  void _select(int index) {
    setState(() {
      _tab = index;
    });
  }

  @override
  Widget build(BuildContext context) {
    // A tab is built when it is opened, so it always shows fresh data.
    Widget body = TeacherHomeTab(
      auth: widget.auth,
      onOpenProfile: () {
        _select(_profileTab);
      },
    );
    if (_tab == _archivedTab) {
      body = const Column(
        children: [
          ScreenHeader(title: 'Archived Papers', showLogo: true),
          Expanded(
            child: Center(
              child: EmptyState(
                title: 'Not connected yet',
                message: 'Archived papers arrive in a later step.',
              ),
            ),
          ),
        ],
      );
    }
    if (_tab == _profileTab) {
      body = ProfileTab(auth: widget.auth, title: 'Faculty Profile');
    }
    return RoleShell(
      tabs: RoleTabs.teacher,
      currentIndex: _tab,
      onSelected: _select,
      body: body,
    );
  }
}
