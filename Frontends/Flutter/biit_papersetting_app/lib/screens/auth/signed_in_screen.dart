import 'package:material_ui/material_ui.dart';

import '../../models/session_info.dart';
import '../../models/user_role.dart';
import '../../services/api_exception.dart';
import '../../services/auth_service.dart';
import '../../widgets/auth/session_panel.dart';
import '../../widgets/shared/app_snack_bar.dart';
import '../shared/account_actions.dart';
import 'role_routes.dart';

// Temporary home page used by every role until its real screens are built.
// It shows who is signed in and allows check, role switch and sign out.
class SignedInScreen extends StatefulWidget {
  const SignedInScreen({super.key, required this.auth, required this.title});

  final AuthService auth;
  final String title;

  @override
  State<SignedInScreen> createState() {
    return _SignedInScreenState();
  }
}

class _SignedInScreenState extends State<SignedInScreen> {
  bool _busy = false;

  // Asks the server whether the session is still valid.
  Future<void> _check() async {
    setState(() {
      _busy = true;
    });
    try {
      await widget.auth.refresh();
      if (!mounted) {
        return;
      }
      showAppSnackBar(context, 'Your session is active.');
    } on ApiException catch (error) {
      _showError(error);
    }
    _stopBusy();
  }

  Future<void> _switchRole(UserRole role) async {
    setState(() {
      _busy = true;
    });
    try {
      final SessionInfo info = await widget.auth.switchRole(role.userRoleId);
      if (!mounted) {
        return;
      }
      openHome(context, widget.auth, info);
      return;
    } on ApiException catch (error) {
      _showError(error);
    }
    _stopBusy();
  }

  // After an ended session the app is already on Login: nothing to show here.
  void _showError(ApiException error) {
    if (!mounted || widget.auth.session.sessionId == null) {
      return;
    }
    showAppSnackBar(context, error.message, isError: true);
  }

  void _stopBusy() {
    if (mounted) {
      setState(() {
        _busy = false;
      });
    }
  }

  @override
  Widget build(BuildContext context) {
    final SessionInfo? info = widget.auth.session.info;
    // The session can be cleared while this page is closing.
    if (info == null) {
      return const Scaffold();
    }
    return Scaffold(
      body: SafeArea(
        child: SessionPanel(
          title: widget.title,
          info: info,
          busy: _busy,
          onCheck: _check,
          onSwitchRole: _switchRole,
          onSignOut: () {
            confirmSignOut(context, widget.auth);
          },
        ),
      ),
    );
  }
}
