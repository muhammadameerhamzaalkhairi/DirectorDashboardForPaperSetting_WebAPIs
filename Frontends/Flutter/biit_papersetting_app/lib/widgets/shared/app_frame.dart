import 'package:material_ui/material_ui.dart';

import '../../theme/app_colors.dart';
import '../../theme/app_dimensions.dart';

// Keeps the app at phone width when the Chrome window is wide, so the layout
// stays like the 420 px Figma frames. On a narrow window it fills the screen.
//
// Used in: main.dart (wraps every screen, dialog and sheet).
class AppFrame extends StatelessWidget {
  const AppFrame({super.key, required this.child});

  final Widget child;

  @override
  Widget build(BuildContext context) {
    return Container(
      // Color of the empty space on both sides of the phone-width area.
      color: AppColors.borderInput,
      alignment: Alignment.topCenter,
      child: Container(
        constraints: const BoxConstraints(maxWidth: AppSizes.designWidth),
        color: AppColors.background,
        child: child,
      ),
    );
  }
}
