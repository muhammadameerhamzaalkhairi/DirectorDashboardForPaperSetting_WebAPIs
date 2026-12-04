import 'package:material_ui/material_ui.dart';

import '../../services/auth_service.dart';
import '../../widgets/shared/role_bottom_nav.dart';
import '../../widgets/shared/role_shell.dart';
import '../shared/profile_tab.dart';
import 'hod_assign_tab.dart';
import 'hod_clo_tab.dart';
import 'hod_home_tab.dart';

// The HOD shell: Home, Assign, CLO Rule and Profile tabs above the bottom bar.
class HodHomeScreen extends StatefulWidget {
  const HodHomeScreen({super.key, required this.auth});

  final AuthService auth;

  @override
  State<HodHomeScreen> createState() {
    return _HodHomeScreenState();
  }
}

class _HodHomeScreenState extends State<HodHomeScreen> {
  static const int _homeTab = 0;
  static const int _assignTab = 1;
  static const int _cloTab = 2;
  static const int _profileTab = 3;

  int _tab = _homeTab;

  void _select(int index) {
    setState(() {
      _tab = index;
    });
  }

  @override
  Widget build(BuildContext context) {
    // A tab is built when it is opened, so it always shows fresh data.
    Widget body = HodHomeTab(
      auth: widget.auth,
      onOpenProfile: () {
        _select(_profileTab);
      },
    );
    if (_tab == _assignTab) {
      body = HodAssignTab(auth: widget.auth);
    }
    if (_tab == _cloTab) {
      body = HodCloTab(auth: widget.auth);
    }
    if (_tab == _profileTab) {
      body = ProfileTab(auth: widget.auth, title: 'HOD Profile');
    }
    return RoleShell(
      tabs: RoleTabs.hod,
      currentIndex: _tab,
      onSelected: _select,
      body: body,
    );
  }
}
