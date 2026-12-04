import 'package:material_ui/material_ui.dart';

import '../../theme/app_colors.dart';
import '../../theme/app_dimensions.dart';
import '../../theme/app_typography.dart';
import '../shared/app_banner.dart';
import '../shared/app_button.dart';
import '../shared/app_text_field.dart';

// The whole login layout: seal, heading, email, password and "Sign in".
// The screen owns the controllers and performs the sign-in.
// - busy shows the spinner and blocks the inputs.
// - errorMessage shows wrong credentials or "server not reachable".
//
// Used in: the Login screen.
class LoginForm extends StatefulWidget {
  const LoginForm({
    super.key,
    required this.emailController,
    required this.passwordController,
    required this.onSubmit,
    this.busy = false,
    this.errorMessage,
  });

  final TextEditingController emailController;
  final TextEditingController passwordController;
  // Called only after both fields pass validation.
  final VoidCallback onSubmit;
  final bool busy;
  final String? errorMessage;

  @override
  State<LoginForm> createState() {
    return _LoginFormState();
  }
}

class _LoginFormState extends State<LoginForm> {
  final GlobalKey<FormState> _formKey = GlobalKey<FormState>();

  // After the first failed attempt the messages update while typing.
  AutovalidateMode _checkMode = AutovalidateMode.disabled;

  void _submit() {
    final FormState? form = _formKey.currentState;
    if (form == null) {
      return;
    }
    if (form.validate()) {
      widget.onSubmit();
    } else {
      setState(() {
        _checkMode = AutovalidateMode.onUserInteraction;
      });
    }
  }

  // ---------- Field rules ----------
  String? _checkEmail(String? value) {
    final String email = (value ?? '').trim();
    if (email.isEmpty) {
      return 'Enter your email.';
    }
    if (!email.contains('@') || !email.contains('.')) {
      return 'Enter a full email address, for example name@biit.edu.pk.';
    }
    return null;
  }

  String? _checkPassword(String? value) {
    if (value == null || value.isEmpty) {
      return 'Enter your password.';
    }
    return null;
  }

  @override
  Widget build(BuildContext context) {
    final List<Widget> column = [
      Center(
        child: Image.asset(
          'assets/images/logo.png',
          width: AppSizes.loginLogo,
          height: AppSizes.loginLogo,
        ),
      ),
      const SizedBox(height: AppSpacing.lg),
      const Text(
        'WELCOME BACK',
        textAlign: TextAlign.center,
        style: AppTextStyles.display,
      ),
      const SizedBox(height: AppSpacing.xs),
      const Text(
        'Sign in to your dashboard',
        textAlign: TextAlign.center,
        style: AppTextStyles.subtitle,
      ),
      const SizedBox(height: AppSpacing.xxl),
      AppTextField(
        label: 'Email',
        hint: 'Enter your email',
        controller: widget.emailController,
        fieldStyle: AppFieldStyle.login,
        prefixIcon: Icons.mail_outline,
        iconColor: AppColors.textPrimary,
        textInputAction: TextInputAction.next,
        keyboardType: TextInputType.emailAddress,
        enabled: !widget.busy,
        validator: _checkEmail,
      ),
      const SizedBox(height: AppSpacing.xl),
      AppTextField(
        label: 'Password',
        hint: 'Enter your password',
        controller: widget.passwordController,
        fieldStyle: AppFieldStyle.login,
        prefixIcon: Icons.lock_outline,
        iconColor: AppColors.textPrimary,
        isPassword: true,
        textInputAction: TextInputAction.done,
        onSubmitted: (String value) {
          _submit();
        },
        enabled: !widget.busy,
        validator: _checkPassword,
      ),
    ];

    final String? problem = widget.errorMessage;
    if (problem != null) {
      column.add(const SizedBox(height: AppSpacing.lg));
      column.add(AppBanner(message: problem, tone: BannerTone.error));
    }

    column.add(const SizedBox(height: AppSpacing.xxl));
    column.add(
      AppButton(
        label: 'Sign in',
        size: AppButtonSize.login,
        expand: true,
        busy: widget.busy,
        onPressed: _submit,
      ),
    );

    return Form(
      key: _formKey,
      autovalidateMode: _checkMode,
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: column,
      ),
    );
  }
}
