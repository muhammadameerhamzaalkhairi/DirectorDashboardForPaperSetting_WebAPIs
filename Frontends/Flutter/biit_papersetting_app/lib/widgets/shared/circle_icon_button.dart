import 'package:material_ui/material_ui.dart';

import '../../theme/app_colors.dart';
import '../../theme/app_dimensions.dart';
import '../../theme/app_shadows.dart';

// A round white button with one icon: back, more, bell, info, close, trash.
//
// Used in: every screen header, sheet headers and course card actions.
class CircleIconButton extends StatelessWidget {
  const CircleIconButton({
    super.key,
    required this.icon,
    required this.tooltip,
    required this.onPressed,
    this.color = AppColors.primary,
    this.showDot = false,
    this.size = AppSizes.headerButton,
    this.outlined = false,
  });

  final IconData icon;
  // Names the button for screen readers and mouse hover.
  final String tooltip;
  final VoidCallback? onPressed;
  final Color color;
  // Red dot for unread notifications.
  final bool showDot;
  final double size;
  // Green ring instead of a shadow (the "i" button on course cards).
  final bool outlined;

  @override
  Widget build(BuildContext context) {
    BoxBorder border = Border.all(color: AppColors.border);
    List<BoxShadow> shadow = AppShadows.headerButton;
    if (outlined) {
      border = Border.all(color: AppColors.primary, width: 2);
      shadow = const [];
    }

    final List<Widget> layers = [
      Container(
        width: size,
        height: size,
        decoration: BoxDecoration(
          color: AppColors.surface,
          shape: BoxShape.circle,
          border: border,
          boxShadow: shadow,
        ),
        child: IconButton(
          onPressed: onPressed,
          tooltip: tooltip,
          padding: EdgeInsets.zero,
          icon: Icon(icon, size: AppSizes.icon, color: color),
        ),
      ),
    ];
    if (showDot) {
      layers.add(
        Container(
          width: AppSpacing.sm,
          height: AppSpacing.sm,
          decoration: const BoxDecoration(
            color: AppColors.notificationDot,
            shape: BoxShape.circle,
          ),
        ),
      );
    }
    return Stack(alignment: Alignment.topRight, children: layers);
  }
}
