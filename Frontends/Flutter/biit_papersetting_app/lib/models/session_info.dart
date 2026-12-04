import 'user_role.dart';

// The signed-in user, the active role and all roles (SessionInfoResponse).
class SessionInfo {
  SessionInfo({
    required this.userId,
    required this.fullName,
    required this.email,
    required this.activeRole,
    required this.roles,
  });

  final int userId;
  final String fullName;
  final String email;
  // Null when the active role is no longer valid.
  final UserRole? activeRole;
  final List<UserRole> roles;

  factory SessionInfo.fromJson(Map<String, dynamic> json) {
    final List<UserRole> roles = [];
    for (final dynamic item in json['roles'] as List<dynamic>) {
      roles.add(UserRole.fromJson(item as Map<String, dynamic>));
    }
    UserRole? activeRole;
    final dynamic active = json['activeRole'];
    if (active != null) {
      activeRole = UserRole.fromJson(active as Map<String, dynamic>);
    }
    return SessionInfo(
      userId: json['userId'] as int,
      fullName: json['fullName'] as String,
      email: json['email'] as String,
      activeRole: activeRole,
      roles: roles,
    );
  }
}
