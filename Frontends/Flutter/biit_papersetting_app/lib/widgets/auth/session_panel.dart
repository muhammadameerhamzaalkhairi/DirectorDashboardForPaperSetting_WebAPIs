import 'package:material_ui/material_ui.dart';

import '../../models/session_info.dart';
import '../../models/user_role.dart';
import '../../theme/app_dimensions.dart';
import '../shared/app_button.dart';
import '../shared/headers.dart';
import '../shared/result_dialog.dart';
import '../shared/section_card.dart';

// Who is signed in, with buttons to check the session, switch role and sign out.
//
// Used in: the temporary home page of every role.
class SessionPanel extends StatelessWidget {
  const SessionPanel({
    super.key,
    required this.title,
    required this.info,
    required this.onCheck,
    required this.onSwitchRole,
    required this.onSignOut,
    this.busy = false,
  });

  final String title;
  final SessionInfo info;
  final VoidCallback onCheck;
  final ValueChanged<UserRole> onSwitchRole;
  final VoidCallback onSignOut;
  // Blocks the buttons while a request is running.
  final bool busy;

  @override
  Widget build(BuildContext context) {
    String roleName = 'None';
    int? activeId;
    final UserRole? active = info.activeRole;
    if (active != null) {
      roleName = active.label;
      activeId = active.userRoleId;
    }

    VoidCallback? signOut = onSignOut;
    if (busy) {
      signOut = null;
    }

    final List<Widget> items = [
      SectionCard(
        child: SummaryList(
          rows: [
            SummaryRow('Name', info.fullName),
            SummaryRow('Email', info.email),
            SummaryRow('Active role', roleName),
          ],
        ),
      ),
      const SizedBox(height: AppSpacing.lg),
      // While busy this button shows the spinner and ignores taps.
      AppButton(
        label: 'Check session',
        variant: AppButtonVariant.outline,
        expand: true,
        busy: busy,
        onPressed: onCheck,
      ),
    ];

    // One button for each other role the user holds.
    for (final UserRole role in info.roles) {
      if (role.userRoleId == activeId) {
        continue;
      }
      VoidCallback? change;
      if (!busy) {
        change = () {
          onSwitchRole(role);
        };
      }
      items.add(const SizedBox(height: AppSpacing.md));
      // A user can be HOD of two departments: add the number to tell them apart.
      String name = role.label;
      for (final UserRole other in info.roles) {
        if (other.userRoleId != role.userRoleId &&
            other.roleCode == role.roleCode) {
          name = '${role.label} (department ${role.departmentId})';
        }
      }
      items.add(
        AppButton(
          label: 'Switch to $name',
          variant: AppButtonVariant.light,
          expand: true,
          onPressed: change,
        ),
      );
    }

    items.add(const SizedBox(height: AppSpacing.md));
    items.add(
      AppButton(
        label: 'Sign out',
        variant: AppButtonVariant.dangerSoft,
        expand: true,
        onPressed: signOut,
      ),
    );

    return Column(
      children: [
        ScreenHeader(
          title: title,
          subtitle: 'Signed in. Screens arrive in later steps.',
          showLogo: true,
        ),
        Expanded(
          child: ListView(
            padding: const EdgeInsets.all(AppSpacing.screen),
            children: items,
          ),
        ),
      ],
    );
  }
}
