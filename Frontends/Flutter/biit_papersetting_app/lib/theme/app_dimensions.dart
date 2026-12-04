// Spacing, corner radius and size values measured in Figma. Widgets use these
// names instead of raw numbers, so spacing stays the same on every screen.

// Gaps and padding. Odd one-off values in Figma are rounded to this scale.
class AppSpacing {
  AppSpacing._();

  static const double xxs = 4;
  static const double xs = 8;
  static const double sm = 10;
  static const double md = 12;
  static const double lg = 16;
  static const double xl = 20;
  static const double xxl = 24;

  // Left and right margin of every screen.
  static const double screen = 20;
}

// Corner radius values.
class AppRadius {
  AppRadius._();

  // Small icon buttons and checkboxes.
  static const double xs = 4;
  // Course badges.
  static const double sm = 6;
  // Compact inputs.
  static const double input = 8;
  // Buttons inside cards.
  static const double button = 10;
  // Banners and menu items.
  static const double md = 12;
  // Cards, large inputs and full-width buttons.
  static const double lg = 16;
  // Dialogs with an accent bar.
  static const double dialog = 20;
  // Bottom navigation bar and result dialogs.
  static const double xl = 24;
  // Search bar.
  static const double search = 25;
  // Top corners of bottom sheets and the session hero card.
  static const double sheet = 28;
  // Fully rounded pills and chips.
  static const double pill = 100;
}

// Fixed heights and widths of recurring elements.
class AppSizes {
  AppSizes._();

  // The Figma phone frames are 420 wide. Wider browser windows keep the app
  // at this width.
  static const double designWidth = 420;

  // Login inputs and the "Sign in" button.
  static const double fieldLarge = 51;
  // Compact inputs and dropdowns.
  static const double fieldCompact = 40;
  static const double searchBar = 44;

  // Full-width and dialog buttons.
  static const double buttonLarge = 48;
  // Buttons inside cards.
  static const double button = 44;
  // Small inline buttons.
  static const double buttonSmall = 32;

  // Round back / menu button in headers.
  static const double headerButton = 40;
  static const double filterChip = 36;
  static const double bottomNavigation = 68;

  static const double avatar = 40;
  static const double avatarLarge = 80;
  static const double headerLogo = 36;
  static const double loginLogo = 191;
  // Icon area at the start of a large input.
  static const double fieldIconArea = 52;
  static const double fieldIconLarge = 24;
  // Top and bottom padding that makes a large input 51 px high.
  static const double fieldLargePadding = 14.5;
  // Space above the logo on the login screen.
  static const double loginTopSpace = 66;

  static const double icon = 20;
  static const double iconSmall = 16;

  static const double dragHandleWidth = 40;
  static const double dragHandleHeight = 4;
  static const double progressBar = 6;
  // Floating "..." menu.
  static const double menuWidth = 160;
  // Inner panels of the green session card.
  static const double heroPanel = 51;
  // Small number box next to "Set".
  static const double marksField = 88;
  // Height of an attached question image.
  static const double questionImage = 120;
  // One chip of the question strip.
  static const double questionChip = 104;
}
