import 'package:material_ui/material_ui.dart';

import '../../theme/app_colors.dart';
import '../../theme/app_dimensions.dart';
import '../../theme/app_shadows.dart';
import '../../theme/app_typography.dart';

// The input looks in the design.
enum AppFieldStyle {
  // Like large, with the bigger text of the login screen.
  login,
  // Tall shadowed input: profile forms.
  large,
  // Small outlined input: marks, comments, dialogs.
  compact,
}

// A labelled text input. For passwords set isPassword: true to get the eye
// button. validator and errorText show a message under the field.
//
// Used in: login, edit profile, question editor, total marks, comments,
// request changes, handover reason, wishlist and row editing.
class AppTextField extends StatefulWidget {
  const AppTextField({
    super.key,
    this.label,
    this.hint,
    this.controller,
    this.fieldStyle = AppFieldStyle.compact,
    this.prefixIcon,
    this.iconColor = AppColors.primary,
    this.onSubmitted,
    this.textInputAction,
    this.isPassword = false,
    this.lines = 1,
    this.enabled = true,
    this.errorText,
    this.validator,
    this.onChanged,
    this.keyboardType,
  });

  final String? label;
  final String? hint;
  final TextEditingController? controller;
  final AppFieldStyle fieldStyle;
  final IconData? prefixIcon;
  final Color iconColor;
  // Called when the user presses Enter or the keyboard action key.
  final ValueChanged<String>? onSubmitted;
  // The keyboard action key, for example "next" or "done".
  final TextInputAction? textInputAction;
  final bool isPassword;
  // Number of visible lines; more than 1 makes a text area.
  final int lines;
  final bool enabled;
  final String? errorText;
  final FormFieldValidator<String>? validator;
  final ValueChanged<String>? onChanged;
  final TextInputType? keyboardType;

  @override
  State<AppTextField> createState() {
    return _AppTextFieldState();
  }
}

class _AppTextFieldState extends State<AppTextField> {
  // Passwords start hidden.
  bool _hidden = true;

  @override
  Widget build(BuildContext context) {
    final bool large = widget.fieldStyle != AppFieldStyle.compact;
    final bool login = widget.fieldStyle == AppFieldStyle.login;

    // ---------- Icons ----------
    Widget? prefix;
    if (widget.prefixIcon != null) {
      Color iconColor = widget.iconColor;
      if (!widget.enabled) {
        iconColor = AppColors.textSecondary;
      }
      double size = AppSizes.icon;
      if (large) {
        size = AppSizes.fieldIconLarge;
      }
      prefix = Icon(widget.prefixIcon, size: size, color: iconColor);
    }

    Widget? suffix;
    if (widget.isPassword) {
      IconData eye = Icons.visibility_outlined;
      String tooltip = 'Show password';
      if (!_hidden) {
        eye = Icons.visibility_off_outlined;
        tooltip = 'Hide password';
      }
      suffix = IconButton(
        tooltip: tooltip,
        icon: Icon(eye, color: AppColors.textPrimary),
        onPressed: () {
          setState(() {
            _hidden = !_hidden;
          });
        },
      );
    }

    // ---------- Text and box style ----------
    TextStyle textStyle = AppTextStyles.body;
    if (large) {
      textStyle = AppTextStyles.fieldValue;
    }
    if (login) {
      textStyle = AppTextStyles.fieldLarge;
    }
    if (!widget.enabled) {
      textStyle = textStyle.copyWith(color: AppColors.textSecondary);
    }

    // The large inputs place their icon 16 px from the left edge.
    if (large && prefix != null) {
      prefix = Padding(
        padding: const EdgeInsets.only(
          left: AppSpacing.lg,
          right: AppSpacing.md,
        ),
        child: prefix,
      );
    }

    InputDecoration decoration = InputDecoration(
      hintText: widget.hint,
      errorText: widget.errorText,
      errorMaxLines: 2,
      prefixIcon: prefix,
      suffixIcon: suffix,
    );
    if (large) {
      // Large inputs have no outline until focused or invalid.
      decoration = decoration.copyWith(
        isDense: true,
        // The mouse pointer does not tint the white box.
        hoverColor: Colors.transparent,
        contentPadding: const EdgeInsets.symmetric(
          horizontal: AppSpacing.lg,
          vertical: AppSizes.fieldLargePadding,
        ),
        hintStyle: textStyle.copyWith(color: AppColors.textHint),
        prefixIconConstraints: const BoxConstraints(
          minWidth: AppSizes.fieldIconArea,
          minHeight: AppSizes.fieldCompact,
        ),
        border: _largeBorder(Colors.transparent),
        enabledBorder: _largeBorder(Colors.transparent),
        disabledBorder: _largeBorder(Colors.transparent),
        focusedBorder: _largeBorder(AppColors.primary),
        errorBorder: _largeBorder(AppColors.errorText),
        focusedErrorBorder: _largeBorder(AppColors.errorText),
      );
    }

    Widget input = TextFormField(
      controller: widget.controller,
      enabled: widget.enabled,
      obscureText: widget.isPassword && _hidden,
      minLines: widget.lines,
      maxLines: widget.lines,
      keyboardType: widget.keyboardType,
      validator: widget.validator,
      onChanged: widget.onChanged,
      onFieldSubmitted: widget.onSubmitted,
      textInputAction: widget.textInputAction,
      style: textStyle,
      decoration: decoration,
    );

    if (large) {
      // The shadow sits behind the input box only, not behind error text.
      input = Stack(
        children: [
          Container(
            height: AppSizes.fieldLarge,
            decoration: BoxDecoration(
              color: AppColors.surface,
              borderRadius: BorderRadius.circular(AppRadius.lg),
              boxShadow: AppShadows.field,
            ),
          ),
          input,
        ],
      );
    }

    // ---------- Optional label above the input ----------
    final String? label = widget.label;
    if (label == null) {
      return input;
    }
    TextStyle labelStyle = AppTextStyles.label;
    if (large) {
      labelStyle = AppTextStyles.fieldLabel;
    }
    return Column(
      mainAxisSize: MainAxisSize.min,
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Text(label, style: labelStyle),
        const SizedBox(height: AppSpacing.xs),
        input,
      ],
    );
  }

  OutlineInputBorder _largeBorder(Color color) {
    return OutlineInputBorder(
      borderRadius: BorderRadius.circular(AppRadius.lg),
      borderSide: BorderSide(color: color),
    );
  }
}

// The rounded search bar.
//
// Used in: homes, topics, CLO manager, archive, courses, assign, CLO rules.
class AppSearchField extends StatelessWidget {
  const AppSearchField({
    super.key,
    required this.hint,
    this.controller,
    this.onChanged,
  });

  final String hint;
  final TextEditingController? controller;
  final ValueChanged<String>? onChanged;

  @override
  Widget build(BuildContext context) {
    final OutlineInputBorder border = OutlineInputBorder(
      borderRadius: BorderRadius.circular(AppRadius.search),
      borderSide: const BorderSide(color: AppColors.border),
    );
    return TextField(
      controller: controller,
      onChanged: onChanged,
      style: AppTextStyles.body,
      decoration: InputDecoration(
        hintText: hint,
        prefixIcon: const Icon(
          Icons.search,
          size: AppSizes.icon,
          color: AppColors.textSecondary,
        ),
        border: border,
        enabledBorder: border,
        focusedBorder: border.copyWith(
          borderSide: const BorderSide(color: AppColors.primary),
        ),
      ),
    );
  }
}
