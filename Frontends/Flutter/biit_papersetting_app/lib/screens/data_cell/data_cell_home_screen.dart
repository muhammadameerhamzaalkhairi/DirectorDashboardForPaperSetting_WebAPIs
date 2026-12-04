import 'package:material_ui/material_ui.dart';

import '../../services/auth_service.dart';
import '../../widgets/shared/role_bottom_nav.dart';
import '../../widgets/shared/role_shell.dart';
import '../shared/profile_tab.dart';
import 'data_cell_home_tab.dart';
import 'data_cell_import_tab.dart';

// The Data Cell shell: Home, Import and Profile tabs above the bottom bar.
class DataCellHomeScreen extends StatefulWidget {
  const DataCellHomeScreen({super.key, required this.auth});

  final AuthService auth;

  @override
  State<DataCellHomeScreen> createState() {
    return _DataCellHomeScreenState();
  }
}

class _DataCellHomeScreenState extends State<DataCellHomeScreen> {
  static const int _homeTab = 0;
  static const int _importTab = 1;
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
    Widget body = DataCellHomeTab(
      auth: widget.auth,
      onOpenProfile: () {
        _select(_profileTab);
      },
    );
    if (_tab == _importTab) {
      body = DataCellImportTab(
        auth: widget.auth,
        onBack: () {
          _select(_homeTab);
        },
      );
    }
    if (_tab == _profileTab) {
      body = ProfileTab(auth: widget.auth, showSessionSettings: true);
    }
    return RoleShell(
      tabs: RoleTabs.dataCell,
      currentIndex: _tab,
      onSelected: _select,
      body: body,
    );
  }
}
