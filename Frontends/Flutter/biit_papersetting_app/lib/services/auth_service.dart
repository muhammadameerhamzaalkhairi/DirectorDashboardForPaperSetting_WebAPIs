import '../models/session_info.dart';
import 'api_client.dart';
import 'api_exception.dart';
import 'app_session.dart';
import 'live_notifications.dart';

// Sign in, sign out, read the session and switch the active role.
class AuthService {
  AuthService({required this.client, LiveNotifications? live})
    : live = live ?? LiveNotifications.off();

  final ApiClient client;
  // Live notifications: opened after sign in, closed after sign out.
  final LiveNotifications live;

  AppSession get session {
    return client.session;
  }

  // POST /api/auth/login. The password is sent once and never kept.
  Future<SessionInfo> signIn(String email, String password) async {
    session.clear();
    final Map<String, dynamic> data = await client.post(
      '/api/auth/login',
      body: {'email': email, 'password': password},
    );
    final SessionInfo info = SessionInfo.fromJson(
      data['session'] as Map<String, dynamic>,
    );
    session.start(data['sessionId'] as String, info);
    // Not awaited: Login must not wait for the live connection.
    live.start(data['sessionId'] as String);
    return info;
  }

  // GET /api/auth/me. Fails with 401 when the session has ended.
  Future<SessionInfo> refresh() async {
    final SessionInfo info = SessionInfo.fromJson(
      await client.get('/api/auth/me'),
    );
    session.update(info);
    return info;
  }

  // POST /api/auth/switch-role makes another own role the active one.
  Future<SessionInfo> switchRole(int userRoleId) async {
    final SessionInfo info = SessionInfo.fromJson(
      await client.post(
        '/api/auth/switch-role',
        body: {'userRoleId': userRoleId},
      ),
    );
    session.update(info);
    return info;
  }

  // POST /api/auth/logout. The app forgets the session even if the call fails.
  // Returns false when the server could not be told.
  Future<bool> signOut() async {
    bool serverInformed = true;
    try {
      await client.post('/api/auth/logout', watchSession: false);
    } on ApiException catch (error) {
      // 401 means the server had already dropped the session.
      if (error.statusCode != 401) {
        serverInformed = false;
      }
    }
    session.clear();
    await live.stop();
    return serverInformed;
  }
}
