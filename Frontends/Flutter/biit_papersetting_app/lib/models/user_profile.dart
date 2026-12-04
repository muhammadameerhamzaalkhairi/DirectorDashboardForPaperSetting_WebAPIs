// The signed-in user's own profile (ProfileResponse).
class UserProfile {
  UserProfile({
    required this.userId,
    required this.fullName,
    required this.email,
    required this.hasPhoto,
    this.phoneNumber,
    this.designation,
    this.departmentCode,
    this.photoUrl,
  });

  final int userId;
  final String fullName;
  final String email;
  final bool hasPhoto;
  final String? phoneNumber;
  final String? designation;
  final String? departmentCode;
  // Path of the photo on the API. It needs the session like any request.
  final String? photoUrl;

  factory UserProfile.fromJson(Map<String, dynamic> json) {
    return UserProfile(
      userId: json['userId'] as int,
      fullName: json['fullName'] as String,
      email: json['email'] as String,
      hasPhoto: json['hasPhoto'] as bool,
      phoneNumber: json['phoneNumber'] as String?,
      designation: json['designation'] as String?,
      departmentCode: json['homeDepartmentCode'] as String?,
      photoUrl: json['photoUrl'] as String?,
    );
  }
}
