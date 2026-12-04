import 'package:material_ui/material_ui.dart';

// All colors of the app, measured from the layer fills and strokes in the
// BIIT Figma file. Names describe the purpose, so a color can be changed here
// once and every widget follows.
class AppColors {
  // The private constructor stops anyone from creating an AppColors object.
  AppColors._();

  // ---------- Brand ----------
  // Dark green used for primary buttons, headings and selected items.
  static const Color primary = Color(0xFF004741);
  // Slightly lighter green for panels placed on top of the primary green.
  static const Color primaryPanel = Color(0xFF145550);

  // ---------- Backgrounds ----------
  // Cream page background behind every screen and bottom sheet.
  static const Color background = Color(0xFFF0EDE4);
  // Cards, inputs, dialogs and the bottom navigation bar.
  static const Color surface = Color(0xFFFFFFFF);
  // Read-only information panel, for example "Current session" in a dialog.
  static const Color surfaceMuted = Color(0xFFF5F7F3);
  // Track behind the Easy / Med / Hard selector.
  static const Color segmentTrack = Color(0xFFEAE7DC);

  // ---------- Text ----------
  static const Color textPrimary = Color(0xFF1A1A1A);
  static const Color textSecondary = Color(0xFF666666);
  // "Submitted by ..." line on paper cards.
  static const Color textMuted = Color(0xFF5F5E5A);
  // Small green-grey helper text, for example "Drag to reorder".
  static const Color textSlate = Color(0xFF5C6B67);
  // "-- Select Teacher --" style dropdown text.
  static const Color textDropdown = Color(0xFF6B7280);
  // Placeholder text inside search bars.
  static const Color textPlaceholder = Color(0xFF7A7A7A);
  // Unselected bottom navigation items.
  static const Color textInactive = Color(0xFFAAAAAA);
  // Login placeholder: black at 40%.
  static const Color textHint = Color(0x66000000);
  // Login subtitle: black at 71%.
  static const Color textSubtitle = Color(0xB5000000);
  // Heading of the approve and request-changes dialogs.
  static const Color textDialogTitle = Color(0xFF202B29);

  // Text and icons placed on the primary green.
  static const Color onPrimary = Color(0xFFFFFFFF);
  // Softer text on the primary green: white at 80%.
  static const Color onPrimarySoft = Color(0xCCFFFFFF);
  // Faint fill on the primary green: white at 8%.
  static const Color onPrimaryFill = Color(0x14FFFFFF);
  // Faint border on the primary green: white at 20%.
  static const Color onPrimaryBorder = Color(0x33FFFFFF);

  // ---------- Borders and lines ----------
  static const Color border = Color(0xFFE0DBCE);
  static const Color borderChip = Color(0xFFDDDDDD);
  static const Color borderInput = Color(0xFFE0DED6);
  static const Color borderMint = Color(0xFFD7DEDA);
  // Unselected radio circles and checkboxes.
  static const Color borderControl = Color(0xFFAAAAAA);
  // Small bar at the top of a bottom sheet.
  static const Color dragHandle = Color(0xFFAAAAAA);
  // Six-dot handle used to drag questions.
  static const Color gripDot = Color(0xFF7E8E87);

  // ---------- Disabled ----------
  static const Color disabledFill = Color(0xFFE0DBCE);
  static const Color disabledText = Color(0xFF666666);

  // ---------- Status colors (background + text pairs) ----------
  // Approved, Submitted, Create a Paper, Valid Row, Easy.
  static const Color successFill = Color(0xFFE8F5E9);
  static const Color successText = Color(0xFF2E7D32);
  // Not Submitted, Changes Required, Pending, Medium.
  static const Color warningFill = Color(0xFFFFF3E0);
  static const Color warningText = Color(0xFFE65100);
  // Waiting for review, Questions to add, similarity notes.
  static const Color infoFill = Color(0xFFE3F2FD);
  static const Color infoText = Color(0xFF1565C0);
  // Rejected.
  static const Color errorFill = Color(0xFFFFEBEE);
  static const Color errorText = Color(0xFFB71C1C);
  // Yellow banner such as "Waiting for 1 teacher".
  static const Color cautionFill = Color(0xFFFFF9E6);
  static const Color cautionText = Color(0xFF8A6D00);

  // ---------- Destructive actions ----------
  // Solid red button, for example "Request Changes".
  static const Color danger = Color(0xFFB3332E);
  // Pale red button, for example "Sign Out from Portal".
  static const Color dangerSoftFill = Color(0xFFFADBD8);
  static const Color dangerSoftText = Color(0xFF900C0F);
  // Trash icons and "Director commented".
  static const Color dangerIcon = Color(0xFF8B3A3A);

  // ---------- Accents ----------
  // Small bar at the top of the approve and request-changes dialogs.
  static const Color approveAccent = Color(0xFF167347);
  static const Color changesAccent = Color(0xFFB33636);
  // Red dot on the notification bell.
  static const Color notificationDot = Color(0xFFDC2626);
  // Amber used only while acting as Director.
  static const Color actingAccent = Color(0xFFF59E0A);
  static const Color onActingAccent = Color(0xFF000000);

  // ---------- Current session indicator ----------
  // Pale ring around the green "session is active" dot.
  static const Color sessionRing = Color(0x80E8F5E9);

  // ---------- Overlays and shadows ----------
  // Dimmed background behind bottom sheets.
  static const Color scrim = Color(0x66000000);
  // Dimmed background behind confirmation dialogs.
  static const Color dialogScrim = Color(0x7A12251F);
}
