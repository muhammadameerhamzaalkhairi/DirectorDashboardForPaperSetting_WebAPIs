import '../models/session_info.dart';

// The current sign-in. It lives only in memory: closing or reloading the app
// signs the user out. Nothing is written to the device.
class AppSession {
  String? _sessionId;
  SessionInfo? _info;

  String? get sessionId {
    return _sessionId;
  }

  SessionInfo? get info {
    return _info;
  }

  void start(String sessionId, SessionInfo info) {
    _sessionId = sessionId;
    _info = info;
  }

  // Used after "switch role" and after reading the session again.
  void update(SessionInfo info) {
    _info = info;
  }

  void clear() {
    _sessionId = null;
    _info = null;
  }
}
