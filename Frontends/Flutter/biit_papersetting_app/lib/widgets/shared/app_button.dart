import 'package:material_ui/material_ui.dart';

import '../../theme/app_colors.dart';
import '../../theme/app_dimensions.dart';
import '../../theme/app_shadows.dart';
import '../../theme/app_typography.dart';

// The color style of a button.
enum AppButtonVariant {
  // Solid green: the main action.
  primary,
  // Solid red: "Request Changes", "Delete Question".
  danger,
  // Pale red: "Sign Out from Portal", "End Active Handover".
  dangerSoft,
  // Green outline: "Cancel" in the question editor.
  outline,
  // White with a grey outline: "Cancel" in dialogs.
  light,
}

// The height and text size of a button.
enum AppButtonSize { login, large, medium, small }

// One button used for every text button in the design.
// Pass onPressed: null to show it disabled, or busy: true while waiting.
//
// Used in: all screens, cards, dialogs and sheets of every role.
class AppButton extends StatelessWidget {
  const AppButton({
    super.key,
    required this.label,
    required this.onPressed,
    this.variant = AppButtonVariant.primary,
    this.tight = false,
    this.size = AppButtonSize.large,
    this.icon,
    this.trailingIcon,
    this.busy = false,
    this.expand = false,
    this.pill = false,
  });

  final String label;
  final VoidCallback? onPressed;
  final AppButtonVariant variant;
  final AppButtonSize size;
  final IconData? icon;
  final IconData? trailingIcon;
  // Shows a spinner and blocks a second tap.
  final bool busy;
  // Takes the full available width.
  final bool expand;
  // Fully rounded ends.
  final bool pill;

  // Little side padding, for several buttons sharing one narrow row.
  final bool tight;

  @override
  Widget build(BuildContext context) {
    // ---------- Colors for the chosen variant ----------
    Color fill = AppColors.primary;
    Color text = AppColors.onPrimary;
    BorderSide side = BorderSide.none;
    if (variant == AppButtonVariant.danger) {
      fill = AppColors.danger;
    } else if (variant == AppButtonVariant.dangerSoft) {
      fill = AppColors.dangerSoftFill;
      text = AppColors.dangerSoftText;
    } else if (variant == AppButtonVariant.outline) {
      fill = Colors.transparent;
      text = AppColors.primary;
      side = const BorderSide(color: AppColors.primary, width: 1.5);
    } else if (variant == AppButtonVariant.light) {
      fill = AppColors.surface;
      text = AppColors.primary;
      side = const BorderSide(color: AppColors.borderMint);
    }

    // ---------- Measurements for the chosen size ----------
    double height = AppSizes.buttonLarge;
    double radius = AppRadius.lg;
    double sidePadding = AppSpacing.lg;
    TextStyle textStyle = AppTextStyles.buttonLarge;
    if (size == AppButtonSize.login) {
      height = AppSizes.fieldLarge;
      textStyle = AppTextStyles.buttonLogin;
    } else if (size == AppButtonSize.medium) {
      height = AppSizes.button;
      radius = AppRadius.button;
      sidePadding = AppSpacing.md;
      textStyle = AppTextStyles.button;
    } else if (size == AppButtonSize.small) {
      height = AppSizes.buttonSmall;
      radius = AppRadius.button;
      sidePadding = AppSpacing.md;
      textStyle = AppTextStyles.buttonSmall;
    }
    if (tight) {
      sidePadding = AppSpacing.xxs;
    }
    if (pill) {
      radius = AppRadius.pill;
    }

    // ---------- Content: spinner or icon, then label, then icon ----------
    final List<Widget> content = [];
    if (busy) {
      content.add(
        SizedBox(
          width: AppSizes.iconSmall,
          height: AppSizes.iconSmall,
          child: CircularProgressIndicator(strokeWidth: 2, color: text),
        ),
      );
      content.add(const SizedBox(width: AppSpacing.xs));
    } else if (icon != null) {
      content.add(Icon(icon, size: AppSizes.iconSmall));
      content.add(const SizedBox(width: AppSpacing.xs));
    }
    content.add(
      Flexible(
        child: Text(label, maxLines: 1, overflow: TextOverflow.ellipsis),
      ),
    );
    if (trailingIcon != null) {
      content.add(const SizedBox(width: AppSpacing.xs));
      content.add(Icon(trailingIcon, size: AppSizes.iconSmall));
    }

    VoidCallback? action = onPressed;
    if (onPressed == null && !busy) {
      // A disabled button is plain grey, without an outline.
      side = BorderSide.none;
    }
    Color disabledFill = AppColors.disabledFill;
    Color disabledText = AppColors.disabledText;
    if (busy) {
      // A busy button cannot be tapped but keeps its own colors.
      action = null;
      disabledFill = fill;
      disabledText = text;
    }

    final Widget button = ElevatedButton(
      onPressed: action,
      style: ElevatedButton.styleFrom(
        backgroundColor: fill,
        foregroundColor: text,
        disabledBackgroundColor: disabledFill,
        disabledForegroundColor: disabledText,
        shadowColor: Colors.transparent,
        elevation: 0,
        side: side,
        textStyle: textStyle,
        minimumSize: Size(0, height),
        padding: EdgeInsets.symmetric(horizontal: sidePadding),
        tapTargetSize: MaterialTapTargetSize.shrinkWrap,
        shape: RoundedRectangleBorder(
          borderRadius: BorderRadius.circular(radius),
        ),
      ),
      child: Row(
        mainAxisSize: MainAxisSize.min,
        mainAxisAlignment: MainAxisAlignment.center,
        children: content,
      ),
    );

    // The login button has the same drop shadow as the login inputs.
    List<BoxShadow> shadow = const [];
    if (size == AppButtonSize.login) {
      shadow = AppShadows.field;
    }
    double? width;
    if (expand) {
      width = double.infinity;
    }

    return Container(
      width: width,
      height: height,
      decoration: BoxDecoration(
        borderRadius: BorderRadius.circular(radius),
        boxShadow: shadow,
      ),
      child: button,
    );
  }
}

// An underlined text link: "Re-upload File", "Cancel", "Edit".
//
// Used in: workbook preview, profile, edit profile and comments.
class TextLinkButton extends StatelessWidget {
  const TextLinkButton({
    super.key,
    required this.label,
    required this.onPressed,
    this.icon,
    this.color = AppColors.textSecondary,
  });

  final String label;
  final VoidCallback? onPressed;
  final IconData? icon;
  final Color color;

  @override
  Widget build(BuildContext context) {
    final List<Widget> content = [
      Text(
        label,
        style: AppTextStyles.button.copyWith(
          color: color,
          decoration: TextDecoration.underline,
          decorationColor: color,
        ),
      ),
    ];
    if (icon != null) {
      content.add(const SizedBox(width: AppSpacing.xxs));
      content.add(Icon(icon, size: AppSizes.iconSmall, color: color));
    }
    return TextButton(
      onPressed: onPressed,
      style: TextButton.styleFrom(
        padding: EdgeInsets.zero,
        // No minimum width, so a short link such as "Reply" lines up.
        minimumSize: const Size(0, AppSizes.buttonSmall),
      ),
      child: Row(mainAxisSize: MainAxisSize.min, children: content),
    );
  }
}
