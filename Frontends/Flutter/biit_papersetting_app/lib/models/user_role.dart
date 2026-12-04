// One role the signed-in user holds (the API's UserRoleResponse).
class UserRole {
  UserRole({
    required this.userRoleId,
    required this.roleCode,
    this.departmentId,
  });

  final int userRoleId;
  // TEACHER, HOD, DIRECTOR or DATA_CELL.
  final String roleCode;
  final int? departmentId;

  factory UserRole.fromJson(Map<String, dynamic> json) {
    return UserRole(
      userRoleId: json['userRoleId'] as int,
      roleCode: json['roleCode'] as String,
      departmentId: json['departmentId'] as int?,
    );
  }

  // The name shown to the user.
  String get label {
    if (roleCode == 'DATA_CELL') {
      return 'Data Cell';
    }
    if (roleCode == 'DIRECTOR') {
      return 'Director';
    }
    if (roleCode == 'HOD') {
      return 'HOD';
    }
    if (roleCode == 'TEACHER') {
      return 'Teacher';
    }
    return roleCode;
  }
}
