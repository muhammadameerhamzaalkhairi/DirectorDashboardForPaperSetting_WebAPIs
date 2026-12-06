import 'package:material_ui/material_ui.dart';

import '../../models/session_info.dart';
import '../../models/user_role.dart';
import '../../services/api_exception.dart';
import '../../services/auth_service.dart';
import '../../theme/app_dimensions.dart';
import '../../theme/app_typography.dart';
import '../../widgets/auth/role_option_card.dart';
import '../../widgets/shared/app_snack_bar.dart';
import '../shared/account_actions.dart';
import 'role_routes.dart';

// Shown after sign-in to a user who is both HOD and Teacher, so they choose
// which dashboard to open instead of landing on one of them.
class RoleSelectionScreen extends StatefulWidget {
  const RoleSelectionScreen({super.key, required this.auth});

  final AuthService auth;

  @override
  State<RoleSelectionScreen> createState() {
    return _RoleSelectionScreenState();
  }
}

class _RoleSelectionScreenState extends State<RoleSelectionScreen> {
  bool _busy = false;

  // Opens the dashboard of the chosen role. The server's active role is
  // changed first when it is a different one.
  Future<void> _choose(UserRole role) async {
    if (_busy) {
      return;
    }
    setState(() {
      _busy = true;
    });
    try {
      SessionInfo? info = widget.auth.session.info;
      if (info == null) {
        return;
      }
      if (info.activeRole?.userRoleId != role.userRoleId) {
        info = await widget.auth.switchRole(role.userRoleId);
      }
      if (!mounted) {
        return;
      }
      openHome(context, widget.auth, info);
      return;
    } on ApiException catch (error) {
      // After an ended session the app is already on Login.
      if (mounted && widget.auth.session.sessionId != null) {
        showAppSnackBar(context, error.message, isError: true);
      }
    }
    if (mounted) {
      setState(() {
        _busy = false;
      });
    }
  }

  UserRole? _roleWithCode(SessionInfo info, String code) {
    for (final UserRole role in info.roles) {
      if (role.roleCode == code) {
        return role;
      }
    }
    return null;
  }

  VoidCallback? _tapFor(UserRole? role) {
    if (role == null || _busy) {
      return null;
    }
    return () {
      _choose(role);
    };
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
        child: ListView(
          padding: const EdgeInsets.fromLTRB(
            AppSpacing.xxl,
            AppSizes.loginTopSpace,
            AppSpacing.xxl,
            AppSpacing.xxl,
          ),
          children: [
            Center(
              child: Image.asset(
                'assets/images/logo.png',
                width: AppSizes.avatarLarge,
                height: AppSizes.avatarLarge,
              ),
            ),
            const SizedBox(height: AppSpacing.xxl),
            Text(
              'Choose your role',
              textAlign: TextAlign.center,
              style: AppTextStyles.screenTitle,
            ),
            const SizedBox(height: AppSpacing.xs),
            Text(
              'Signed in as ${info.fullName}',
              textAlign: TextAlign.center,
              style: AppTextStyles.bodySmall,
            ),
            const SizedBox(height: AppSpacing.xxl),
            RoleOptionCard(
              title: 'HOD',
              description: 'Access the HOD Dashboard.',
              icon: Icons.account_balance_outlined,
              onTap: _tapFor(_roleWithCode(info, 'HOD')),
            ),
            const SizedBox(height: AppSpacing.lg),
            RoleOptionCard(
              title: 'Teacher',
              description: 'Access the Teacher Dashboard.',
              icon: Icons.school_outlined,
              onTap: _tapFor(_roleWithCode(info, 'TEACHER')),
            ),
            const SizedBox(height: AppSpacing.xxl),
            TextButton(
              onPressed: () {
                confirmSignOut(context, widget.auth);
              },
              child: const Text('Sign out'),
            ),
          ],
        ),
      ),
    );
  }
}
