import 'package:http/http.dart' as http;
import 'package:material_ui/material_ui.dart';

import 'screens/auth/login_screen.dart';
import 'screens/auth/role_routes.dart';
import 'services/api_client.dart';
import 'services/app_session.dart';
import 'models/app_notification.dart';
import 'screens/shared/notifications_screen.dart';
import 'services/auth_service.dart';
import 'services/live_notifications.dart';
import 'theme/app_scroll_behavior.dart';
import 'theme/app_theme.dart';
import 'widgets/shared/app_frame.dart';

// The app starts here.
void main() {
  runApp(const BiitApp());
}

// Root widget: creates the services, applies the theme and opens Login.
class BiitApp extends StatefulWidget {
  const BiitApp({super.key, this.httpClient});

  // Tests pass a pretend client. The app itself leaves this empty.
  final http.Client? httpClient;

  @override
  State<BiitApp> createState() {
    return _BiitAppState();
  }
}

class _BiitAppState extends State<BiitApp> {
  // Lets the app open Login from outside a screen when the session ends.
  final GlobalKey<NavigatorState> _navigator = GlobalKey<NavigatorState>();
  // Shows the popup for a live notification above whatever screen is open.
  final GlobalKey<ScaffoldMessengerState> _messenger =
      GlobalKey<ScaffoldMessengerState>();

  late final AuthService _auth;

  @override
  void initState() {
    super.initState();
    // One session and one API client are shared by every screen.
    final ApiClient client = ApiClient(
      session: AppSession(),
      httpClient: widget.httpClient,
    );
    client.onSessionEnded = _handleSessionEnded;
    // Tests pass a pretend client and need no live connection.
    LiveNotifications live = LiveNotifications.off();
    if (widget.httpClient == null) {
      live = LiveNotifications();
    }
    _auth = AuthService(client: client, live: live);
    _auth.live.addReceivedListener(_showPopup);
  }

  @override
  void dispose() {
    _auth.live.removeReceivedListener(_showPopup);
    super.dispose();
  }

  // A new comment (the server sets popup) appears as a message with "View".
  void _showPopup(AppNotification item) {
    if (!item.popup) {
      return;
    }
    final ScaffoldMessengerState? messenger = _messenger.currentState;
    if (messenger == null) {
      return;
    }
    messenger.hideCurrentSnackBar();
    messenger.showSnackBar(
      SnackBar(
        content: Text(item.message),
        duration: const Duration(seconds: 8),
        action: SnackBarAction(
          label: 'View',
          onPressed: () {
            final NavigatorState? navigator = _navigator.currentState;
            if (navigator != null) {
              openNotifications(navigator, _auth);
            }
          },
        ),
      ),
    );
  }

  void _handleSessionEnded(String message) {
    _auth.live.stop();
    final NavigatorState? navigator = _navigator.currentState;
    if (navigator != null) {
      openLogin(navigator, _auth, notice: message);
    }
  }

  @override
  Widget build(BuildContext context) {
    return MaterialApp(
      title: 'BIIT Paper Setting',
      debugShowCheckedModeBanner: false,
      theme: AppTheme.light(),
      scrollBehavior: const AppScrollBehavior(),
      navigatorKey: _navigator,
      scaffoldMessengerKey: _messenger,
      // Keeps every screen, dialog and sheet at phone width in Chrome.
      builder: (BuildContext context, Widget? child) {
        return AppFrame(child: child ?? const SizedBox());
      },
      // Every user starts at Login. The widget gallery of Step 4 is still in
      // screens/gallery/ but is no longer opened.
      home: LoginScreen(auth: _auth),
    );
  }
}
