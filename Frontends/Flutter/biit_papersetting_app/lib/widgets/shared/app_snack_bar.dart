import 'package:material_ui/material_ui.dart';

import '../../theme/app_colors.dart';

// Shows a short message at the bottom of the screen.
// - isError: true uses the red background.
// - onUndo adds an "Undo" button, for example after "Moved to Paper".
//
// Used in: every screen after saving, sending, restoring or failing.
void showAppSnackBar(
  BuildContext context,
  String message, {
  bool isError = false,
  VoidCallback? onUndo,
}) {
  Color? fill;
  if (isError) {
    fill = AppColors.danger;
  }
  SnackBarAction? action;
  if (onUndo != null) {
    action = SnackBarAction(label: 'Undo', onPressed: onUndo);
  }
  final ScaffoldMessengerState messenger = ScaffoldMessenger.of(context);
  // A new message replaces the old one instead of waiting behind it.
  messenger.hideCurrentSnackBar();
  messenger.showSnackBar(
    SnackBar(
      content: Text(message),
      backgroundColor: fill,
      action: action,
      // A message with "Undo" must still close on its own, or it would keep
      // covering the buttons at the bottom of the screen.
      persist: false,
      duration: const Duration(seconds: 6),
    ),
  );
}
