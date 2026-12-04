import 'package:material_ui/material_ui.dart';

import '../../theme/app_colors.dart';
import '../../theme/app_dimensions.dart';
import '../../theme/app_shadows.dart';

// The white rounded container that groups content.
//
// Used in: workspace, editor, course details, review, preview and lists.
class SectionCard extends StatelessWidget {
  const SectionCard({
    super.key,
    required this.child,
    this.padding = const EdgeInsets.all(AppSpacing.lg),
    this.outline,
    this.shadow = true,
  });

  final Widget child;
  final EdgeInsets padding;
  // Optional border color, for example green for a selected card.
  final Color? outline;
  final bool shadow;

  @override
  Widget build(BuildContext context) {
    BoxBorder? border;
    final Color? color = outline;
    if (color != null) {
      border = Border.all(color: color);
    }
    List<BoxShadow> shadows = const [];
    if (shadow) {
      shadows = AppShadows.panel;
    }
    return Container(
      width: double.infinity,
      padding: padding,
      decoration: BoxDecoration(
        color: AppColors.surface,
        borderRadius: BorderRadius.circular(AppRadius.lg),
        border: border,
        boxShadow: shadows,
      ),
      // A transparent Card lets taps inside show their ripple on top of white.
      child: Card(color: Colors.transparent, child: child),
    );
  }
}
