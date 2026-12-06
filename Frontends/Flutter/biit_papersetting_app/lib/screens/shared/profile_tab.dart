import 'dart:typed_data';

import 'package:material_ui/material_ui.dart';

import '../../models/current_exam.dart';
import '../../models/user_profile.dart';
import '../../services/api_exception.dart';
import '../../services/auth_service.dart';
import '../../services/dashboard_service.dart';
import '../../services/profile_service.dart';
import '../../widgets/data_cell/session_settings_dialog.dart';
import '../../widgets/shared/app_snack_bar.dart';
import '../../widgets/shared/circle_icon_button.dart';
import '../../widgets/shared/headers.dart';
import '../../widgets/shared/overflow_menu.dart';
import '../../widgets/shared/profile_view.dart';
import '../../widgets/shared/profile_widgets.dart';
import '../../widgets/shared/state_views.dart';
import 'account_actions.dart';
import 'notifications_screen.dart';
import 'edit_profile_screen.dart';

// The Profile tab. showSessionSettings adds the Data Cell row.
class ProfileTab extends StatefulWidget {
  const ProfileTab({
    super.key,
    required this.auth,
    this.showSessionSettings = false,
    this.title = 'Profile',
    this.extraMenu = const [],
  });

  final AuthService auth;
  final bool showSessionSettings;
  final String title;
  // More rows under Notifications, such as the Director's Role Handover.
  final List<MenuTile> extraMenu;

  @override
  State<ProfileTab> createState() {
    return _ProfileTabState();
  }
}

class _ProfileTabState extends State<ProfileTab> {
  late final ProfileService _profiles;

  bool _loading = true;
  ApiException? _error;
  UserProfile? _profile;
  Uint8List? _photoBytes;

  @override
  void initState() {
    super.initState();
    _profiles = ProfileService(client: widget.auth.client);
    _load();
  }

  Future<void> _load() async {
    setState(() {
      _loading = true;
      _error = null;
    });
    try {
      final UserProfile profile = await _profiles.load();
      final Uint8List? photo = await _profiles.loadPhoto(profile);
      if (!mounted) {
        return;
      }
      setState(() {
        _profile = profile;
        _photoBytes = photo;
        _loading = false;
      });
    } on ApiException catch (error) {
      if (!mounted) {
        return;
      }
      setState(() {
        _error = error;
        _loading = false;
      });
    }
  }

  Future<void> _edit(UserProfile profile) async {
    await Navigator.of(context).push(
      MaterialPageRoute<void>(
        builder: (BuildContext pageContext) {
          return EditProfileScreen(
            service: _profiles,
            profile: profile,
            photoBytes: _photoBytes,
          );
        },
      ),
    );
    // Read again: the name, phone or photo may have changed.
    if (mounted && widget.auth.session.sessionId != null) {
      await _load();
    }
  }

  // Shows the current session. It changes only by confirming a datesheet.
  Future<void> _openSessionSettings() async {
    CurrentExam exam;
    try {
      exam = await DashboardService(client: widget.auth.client).currentExam();
    } on ApiException catch (error) {
      if (mounted && widget.auth.session.sessionId != null) {
        showAppSnackBar(context, error.message, isError: true);
      }
      return;
    }
    if (!mounted) {
      return;
    }
    await showDialog<bool>(
      context: context,
      builder: (BuildContext dialogContext) {
        return SessionSettingsDialog(currentSession: exam.label);
      },
    );
  }

  Future<void> _openMenu() async {
    final List<MenuOption> options = [
      const MenuOption(value: 'refresh', label: 'Refresh', icon: Icons.refresh),
    ];
    options.addAll(switchRoleOptions(widget.auth));
    options.add(
      const MenuOption(value: 'logout', label: 'Log out', icon: Icons.logout),
    );
    final String? choice = await showOverflowMenu(context, options);
    if (choice == null || !mounted) {
      return;
    }
    if (choice == 'refresh') {
      await _load();
    } else if (choice == 'logout') {
      await confirmSignOut(context, widget.auth);
    } else {
      await handleSwitchRole(context, widget.auth, choice);
    }
  }

  Widget _content() {
    if (_loading) {
      return const LoadingView();
    }
    final ApiException? error = _error;
    final UserProfile? profile = _profile;
    if (error != null || profile == null) {
      return Center(
        child: ErrorState(
          message: error?.message ?? 'The page could not be loaded.',
          offline: error?.statusCode == 0,
          onRetry: _load,
        ),
      );
    }

    ImageProvider? photo;
    final Uint8List? bytes = _photoBytes;
    if (bytes != null) {
      photo = MemoryImage(bytes);
    }

    final List<MenuTile> menu = [
      MenuTile(
        icon: Icons.notifications_none,
        label: 'Notifications',
        onTap: () {
          openNotifications(Navigator.of(context), widget.auth);
        },
      ),
    ];
    if (widget.showSessionSettings) {
      menu.add(
        MenuTile(
          icon: Icons.calendar_month_outlined,
          label: 'Session Settings',
          onTap: _openSessionSettings,
        ),
      );
    }

    menu.addAll(widget.extraMenu);

    return ProfileView(
      name: profile.fullName,
      designation: profile.designation ?? '',
      department: profile.departmentCode ?? '',
      photo: photo,
      menu: menu,
      onEdit: () {
        _edit(profile);
      },
      onSignOut: () {
        confirmSignOut(context, widget.auth);
      },
    );
  }

  @override
  Widget build(BuildContext context) {
    return Column(
      children: [
        ScreenHeader(
          title: widget.title,
          showLogo: true,
          actions: [
            CircleIconButton(
              icon: Icons.more_horiz,
              tooltip: 'More options',
              onPressed: _openMenu,
            ),
          ],
        ),
        Expanded(child: _content()),
      ],
    );
  }
}
