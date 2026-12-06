import 'package:material_ui/material_ui.dart';

import '../../models/session_info.dart';
import '../../models/user_role.dart';
import '../../services/auth_service.dart';
import '../data_cell/data_cell_home_screen.dart';
import '../director/director_home_screen.dart';
import '../hod/hod_home_screen.dart';
import '../teacher/teacher_home_screen.dart';
import 'login_screen.dart';
import 'role_selection_screen.dart';

// The home page that belongs to the active role.
Widget homeScreenFor(AuthService auth, SessionInfo info) {
  final UserRole? role = info.activeRole;
  if (role != null) {
    if (role.roleCode == 'DATA_CELL') {
      return DataCellHomeScreen(auth: auth);
    }
    if (role.roleCode == 'DIRECTOR') {
      return DirectorHomeScreen(auth: auth);
    }
    if (role.roleCode == 'HOD') {
      return HodHomeScreen(auth: auth);
    }
    if (role.roleCode == 'TEACHER') {
      return TeacherHomeScreen(auth: auth);
    }
  }
  return LoginScreen(
    auth: auth,
    notice: 'Your account has no role this app can open.',
  );
}

// True for a user who is both HOD and Teacher: they choose the dashboard.
bool needsRoleChoice(SessionInfo info) {
  bool isHod = false;
  bool isTeacher = false;
  for (final UserRole role in info.roles) {
    if (role.roleCode == 'HOD') {
      isHod = true;
    }
    if (role.roleCode == 'TEACHER') {
      isTeacher = true;
    }
  }
  return isHod && isTeacher;
}

// Used right after sign-in: the Role Selection screen for an HOD who is also
// a Teacher, otherwise the home page of the active role.
void openAfterSignIn(BuildContext context, AuthService auth, SessionInfo info) {
  if (!needsRoleChoice(info)) {
    openHome(context, auth, info);
    return;
  }
  Navigator.of(context).pushAndRemoveUntil(
    MaterialPageRoute<void>(
      builder: (BuildContext pageContext) {
        return RoleSelectionScreen(auth: auth);
      },
    ),
    (Route<dynamic> route) {
      return false;
    },
  );
}

// Replaces every open page with the home page of the role.
void openHome(BuildContext context, AuthService auth, SessionInfo info) {
  Navigator.of(context).pushAndRemoveUntil(
    MaterialPageRoute<void>(
      builder: (BuildContext pageContext) {
        return homeScreenFor(auth, info);
      },
    ),
    (Route<dynamic> route) {
      return false;
    },
  );
}

// Replaces every open page with Login, so "back" cannot return.
void openLogin(NavigatorState navigator, AuthService auth, {String? notice}) {
  navigator.pushAndRemoveUntil(
    MaterialPageRoute<void>(
      builder: (BuildContext pageContext) {
        return LoginScreen(auth: auth, notice: notice);
      },
    ),
    (Route<dynamic> route) {
      return false;
    },
  );
}
