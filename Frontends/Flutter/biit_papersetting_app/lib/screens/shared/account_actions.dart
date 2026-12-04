import 'package:material_ui/material_ui.dart';

import '../../models/session_info.dart';
import '../../models/user_role.dart';
import '../../services/api_exception.dart';
import '../../services/auth_service.dart';
import '../../widgets/shared/app_snack_bar.dart';
import '../../widgets/shared/confirm_dialog.dart';
import '../../widgets/shared/overflow_menu.dart';
import '../auth/role_routes.dart';

// Actions every role offers: sign out and switching to another own role.

// The "..." menu of a home tab: Profile, Refresh, other roles and Log out.
Future<void> openHomeMenu(
  BuildContext context,
  AuthService auth, {
  required VoidCallback onProfile,
  required VoidCallback onRefresh,
  // Entries of one role, shown after "Profile".
  List<MenuOption> extras = const [],
  ValueChanged<String>? onExtra,
}) async {
  final List<MenuOption> options = [
    const MenuOption(
      value: 'profile',
      label: 'Profile',
      icon: Icons.person_outline,
    ),
  ];
  options.addAll(extras);
  options.add(
    const MenuOption(value: 'refresh', label: 'Refresh', icon: Icons.refresh),
  );
  options.addAll(switchRoleOptions(auth));
  options.add(
    const MenuOption(value: 'logout', label: 'Log out', icon: Icons.logout),
  );
  final String? choice = await showOverflowMenu(context, options);
  if (choice == null || !context.mounted) {
    return;
  }
  bool isExtra = false;
  for (final MenuOption option in extras) {
    if (option.value == choice) {
      isExtra = true;
    }
  }
  if (isExtra) {
    onExtra?.call(choice);
  } else if (choice == 'profile') {
    onProfile();
  } else if (choice == 'refresh') {
    onRefresh();
  } else if (choice == 'logout') {
    await confirmSignOut(context, auth);
  } else {
    await handleSwitchRole(context, auth, choice);
  }
}

// Asks first, then signs out and opens Login.
Future<void> confirmSignOut(BuildContext context, AuthService auth) async {
  final NavigatorState navigator = Navigator.of(context);
  String? notice;
  final bool confirmed = await showConfirmDialog(
    context,
    ConfirmDialog(
      title: 'Sign out?',
      message: 'You will need to sign in again.',
      confirmLabel: 'Sign out',
      onConfirm: (String comment) async {
        final bool serverInformed = await auth.signOut();
        if (!serverInformed) {
          notice =
              'Signed out on this device. The server could not be reached.';
        }
        return null;
      },
    ),
  );
  if (confirmed) {
    openLogin(navigator, auth, notice: notice);
  }
}

// One "..." menu row for each other role of the user.
List<MenuOption> switchRoleOptions(AuthService auth) {
  final List<MenuOption> options = [];
  final SessionInfo? info = auth.session.info;
  if (info == null) {
    return options;
  }
  for (final UserRole role in info.roles) {
    if (role.userRoleId == info.activeRole?.userRoleId) {
      continue;
    }
    options.add(
      MenuOption(
        value: 'role:${role.userRoleId}',
        label: 'Switch to ${role.label}',
        icon: Icons.swap_horiz,
      ),
    );
  }
  return options;
}

// Handles a value from switchRoleOptions. Returns false for other values.
Future<bool> handleSwitchRole(
  BuildContext context,
  AuthService auth,
  String value,
) async {
  if (!value.startsWith('role:')) {
    return false;
  }
  final int userRoleId = int.parse(value.substring('role:'.length));
  try {
    final SessionInfo info = await auth.switchRole(userRoleId);
    if (context.mounted) {
      openHome(context, auth, info);
    }
  } on ApiException catch (error) {
    // After an ended session the app is already on Login.
    if (context.mounted && auth.session.sessionId != null) {
      showAppSnackBar(context, error.message, isError: true);
    }
  }
  return true;
}
