import 'package:material_ui/material_ui.dart';

import '../../models/session_info.dart';
import '../../services/api_exception.dart';
import '../../services/auth_service.dart';
import '../../theme/app_dimensions.dart';
import '../../widgets/auth/login_form.dart';
import 'role_routes.dart';

// The first screen of the app (Figma frame "Director login").
// It signs in through the API and opens the page of the active role.
class LoginScreen extends StatefulWidget {
  const LoginScreen({super.key, required this.auth, this.notice});

  final AuthService auth;
  // Shown above the button, for example after the session has ended.
  final String? notice;

  @override
  State<LoginScreen> createState() {
    return _LoginScreenState();
  }
}

class _LoginScreenState extends State<LoginScreen> {
  final TextEditingController _email = TextEditingController();
  final TextEditingController _password = TextEditingController();

  bool _busy = false;
  String? _error;

  @override
  void initState() {
    super.initState();
    _error = widget.notice;
  }

  @override
  void dispose() {
    // Controllers must be released when the screen is removed.
    _email.dispose();
    _password.dispose();
    super.dispose();
  }

  // Runs only after the form has accepted both fields.
  Future<void> _signIn() async {
    // The Enter key must not send a second request.
    if (_busy) {
      return;
    }
    // Closes the keyboard.
    FocusScope.of(context).unfocus();
    setState(() {
      _busy = true;
      _error = null;
    });
    try {
      final SessionInfo info = await widget.auth.signIn(
        _email.text.trim(),
        _password.text,
      );
      if (!mounted) {
        return;
      }
      openAfterSignIn(context, widget.auth, info);
    } on ApiException catch (error) {
      if (!mounted) {
        return;
      }
      setState(() {
        _busy = false;
        _error = error.message;
      });
    }
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      body: SafeArea(
        // Scrolls when the window is short or the keyboard is open.
        child: SingleChildScrollView(
          padding: const EdgeInsets.fromLTRB(
            AppSpacing.xxl,
            AppSizes.loginTopSpace,
            AppSpacing.xxl,
            AppSpacing.xxl,
          ),
          child: LoginForm(
            emailController: _email,
            passwordController: _password,
            onSubmit: _signIn,
            busy: _busy,
            errorMessage: _error,
          ),
        ),
      ),
    );
  }
}
