import 'dart:typed_data';

import '../models/user_profile.dart';
import 'api_client.dart';
import 'api_exception.dart';

// The user's own profile: read, change name and phone, add or remove a photo.
class ProfileService {
  ProfileService({required this.client});

  // The API refuses larger photos.
  static const int maxPhotoBytes = 2 * 1024 * 1024;

  final ApiClient client;

  Future<UserProfile> load() async {
    return UserProfile.fromJson(await client.get('/api/profile'));
  }

  // Null when there is no photo or it cannot be read: initials are shown then.
  Future<Uint8List?> loadPhoto(UserProfile profile) async {
    final String? path = profile.photoUrl;
    if (path == null) {
      return null;
    }
    try {
      return await client.getBytes(path);
    } on ApiException {
      return null;
    }
  }

  // PUT /api/profile saves the two fields staff may change themselves.
  Future<UserProfile> save(String fullName, String phoneNumber) async {
    return UserProfile.fromJson(
      await client.put('/api/profile', {
        'fullName': fullName,
        'phoneNumber': phoneNumber,
      }),
    );
  }

  Future<UserProfile> uploadPhoto(String fileName, Uint8List bytes) async {
    return UserProfile.fromJson(
      await client.upload('/api/profile/photo', fileName, bytes),
    );
  }

  Future<UserProfile> removePhoto() async {
    return UserProfile.fromJson(await client.delete('/api/profile/photo'));
  }
}
