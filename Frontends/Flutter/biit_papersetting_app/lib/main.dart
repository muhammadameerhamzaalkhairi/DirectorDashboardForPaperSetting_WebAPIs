import 'package:http/http.dart' as http;
import 'package:material_ui/material_ui.dart';

import 'screens/auth/login_screen.dart';
import 'screens/auth/role_routes.dart';
import 'services/api_client.dart';
import 'services/app_session.dart';
import 'services/auth_service.dart';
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
    _auth = AuthService(client: client);
  }

  void _handleSessionEnded(String message) {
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
