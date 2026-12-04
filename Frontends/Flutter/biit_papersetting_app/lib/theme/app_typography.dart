import 'package:material_ui/material_ui.dart';

import 'app_colors.dart';

// Text styles taken from the Figma text layers. Every style uses Inter.
// Figma uses no letter spacing except where noted, so it is set to 0 here;
// otherwise Flutter's default Material spacing would be added.
// A few Figma layers use "SF Pro"; they are mapped to Inter at the same size
// and weight so the whole app has one font.
class AppTextStyles {
  AppTextStyles._();

  static const String fontFamily = 'Inter';

  // ---------- Large headings ----------
  // "WELCOME BACK" on the login screen (the screen passes upper-case text).
  static const TextStyle display = TextStyle(
    fontFamily: fontFamily,
    letterSpacing: 0,
    fontSize: 35,
    height: 1.2,
    fontWeight: FontWeight.w800,
    color: AppColors.textPrimary,
  );

  // "Sign in to your dashboard".
  static const TextStyle subtitle = TextStyle(
    fontFamily: fontFamily,
    letterSpacing: 0,
    fontSize: 20,
    height: 1.2,
    fontWeight: FontWeight.w300,
    color: AppColors.textSubtitle,
  );

  // "Import Successful!" and "Paper Submitted!".
  static const TextStyle successTitle = TextStyle(
    fontFamily: fontFamily,
    letterSpacing: 0,
    fontSize: 24,
    fontWeight: FontWeight.w800,
    color: AppColors.textPrimary,
  );

  // Titles of dialogs and large sheets: "Add a wish", "Role Handover".
  static const TextStyle dialogTitle = TextStyle(
    fontFamily: fontFamily,
    letterSpacing: 0,
    fontSize: 22,
    fontWeight: FontWeight.w700,
    color: AppColors.textPrimary,
  );

  // Screen titles in the header: "Import Academic Data".
  static const TextStyle screenTitle = TextStyle(
    fontFamily: fontFamily,
    letterSpacing: 0,
    fontSize: 20,
    fontWeight: FontWeight.w700,
    color: AppColors.textPrimary,
  );

  // ---------- Titles inside a screen ----------
  // Course names and section headings.
  static const TextStyle sectionTitle = TextStyle(
    fontFamily: fontFamily,
    letterSpacing: 0,
    fontSize: 18,
    fontWeight: FontWeight.w700,
    color: AppColors.textPrimary,
  );

  // Signed-in user's name in the home header.
  static const TextStyle userName = TextStyle(
    fontFamily: fontFamily,
    fontSize: 18,
    fontWeight: FontWeight.w700,
    height: 22 / 18,
    letterSpacing: -0.5,
    color: AppColors.textPrimary,
  );

  // Designation under the user's name.
  static const TextStyle userRole = TextStyle(
    fontFamily: fontFamily,
    fontSize: 12,
    fontWeight: FontWeight.w400,
    height: 16 / 12,
    letterSpacing: -0.5,
    color: AppColors.textSecondary,
  );

  static const TextStyle cardTitle = TextStyle(
    fontFamily: fontFamily,
    letterSpacing: 0,
    fontSize: 16,
    fontWeight: FontWeight.w700,
    color: AppColors.textPrimary,
  );

  // ---------- Forms ----------
  // Field labels above the login inputs.
  static const TextStyle fieldLabel = TextStyle(
    fontFamily: fontFamily,
    letterSpacing: 0,
    fontSize: 15,
    height: 1.2,
    fontWeight: FontWeight.w600,
    color: AppColors.textPrimary,
  );

  // Typed text and placeholder in the large login inputs.
  static const TextStyle fieldLarge = TextStyle(
    fontFamily: fontFamily,
    letterSpacing: 0,
    fontSize: 18,
    height: 22 / 18,
    fontWeight: FontWeight.w400,
    color: AppColors.textPrimary,
  );

  // Values in the profile form.
  static const TextStyle fieldValue = TextStyle(
    fontFamily: fontFamily,
    letterSpacing: 0,
    fontSize: 16,
    height: 22 / 16,
    fontWeight: FontWeight.w500,
    color: AppColors.textPrimary,
  );

  // ---------- Body text ----------
  static const TextStyle body = TextStyle(
    fontFamily: fontFamily,
    letterSpacing: 0,
    fontSize: 14,
    fontWeight: FontWeight.w400,
    height: 20 / 14,
    color: AppColors.textPrimary,
  );

  static const TextStyle bodySmall = TextStyle(
    fontFamily: fontFamily,
    letterSpacing: 0,
    fontSize: 13,
    fontWeight: FontWeight.w400,
    height: 18 / 13,
    color: AppColors.textPrimary,
  );

  // Rows such as "Notifications" in the profile screen.
  static const TextStyle menuItem = TextStyle(
    fontFamily: fontFamily,
    letterSpacing: 0,
    fontSize: 15,
    fontWeight: FontWeight.w500,
    color: AppColors.textPrimary,
  );

  // ---------- Buttons ----------
  // "Sign in" on the login screen.
  static const TextStyle buttonLogin = TextStyle(
    fontFamily: fontFamily,
    letterSpacing: 0,
    fontSize: 20,
    fontWeight: FontWeight.w400,
  );

  // Full-width action buttons: "Confirm Import".
  static const TextStyle buttonLarge = TextStyle(
    fontFamily: fontFamily,
    letterSpacing: 0,
    fontSize: 16,
    fontWeight: FontWeight.w700,
  );

  // Normal buttons: "Submit", "Workspace".
  static const TextStyle button = TextStyle(
    fontFamily: fontFamily,
    letterSpacing: 0,
    fontSize: 14,
    fontWeight: FontWeight.w600,
  );

  // Small buttons: "Done", "+ Add CLO".
  static const TextStyle buttonSmall = TextStyle(
    fontFamily: fontFamily,
    letterSpacing: 0,
    fontSize: 13,
    fontWeight: FontWeight.w600,
  );

  // ---------- Small text ----------
  // Course codes and column headings.
  static const TextStyle label = TextStyle(
    fontFamily: fontFamily,
    letterSpacing: 0,
    fontSize: 12,
    fontWeight: FontWeight.w700,
    color: AppColors.textPrimary,
  );

  // Filter chips: "All", "Submitted".
  static const TextStyle chip = TextStyle(
    fontFamily: fontFamily,
    letterSpacing: 0,
    fontSize: 12,
    fontWeight: FontWeight.w600,
    color: AppColors.textPrimary,
  );

  static const TextStyle caption = TextStyle(
    fontFamily: fontFamily,
    letterSpacing: 0,
    fontSize: 11,
    fontWeight: FontWeight.w500,
    color: AppColors.textSecondary,
  );

  // Selected bottom navigation label.
  static const TextStyle navLabel = TextStyle(
    fontFamily: fontFamily,
    letterSpacing: 0,
    fontSize: 10,
    fontWeight: FontWeight.w600,
  );

  // Tiny status pill on course cards. Figma uses 8 px.
  static const TextStyle badge = TextStyle(
    fontFamily: fontFamily,
    letterSpacing: 0,
    fontSize: 8,
    fontWeight: FontWeight.w700,
  );

  // Italic note such as "The Director will review and provide feedback."
  static const TextStyle note = TextStyle(
    fontFamily: fontFamily,
    letterSpacing: 0,
    fontSize: 12,
    fontWeight: FontWeight.w400,
    fontStyle: FontStyle.italic,
    color: AppColors.textSecondary,
  );

  // Connects the styles above to Flutter's standard text roles, so built-in
  // widgets (dialogs, list tiles and so on) also use the Figma typography.
  static const TextTheme textTheme = TextTheme(
    displaySmall: display,
    headlineSmall: successTitle,
    titleLarge: screenTitle,
    titleMedium: sectionTitle,
    titleSmall: cardTitle,
    bodyLarge: fieldValue,
    bodyMedium: body,
    bodySmall: bodySmall,
    labelLarge: button,
    labelMedium: label,
    labelSmall: caption,
  );
}
