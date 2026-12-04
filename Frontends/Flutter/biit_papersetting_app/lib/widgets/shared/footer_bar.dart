import 'package:material_ui/material_ui.dart';

import '../../theme/app_colors.dart';
import '../../theme/app_dimensions.dart';
import 'app_button.dart';

// The fixed bar at the bottom of a screen: one main button, with an optional
// outline button before it.
//
// Used in: paper workspace and question editor.
class FooterBar extends StatelessWidget {
  const FooterBar({
    super.key,
    required this.label,
    required this.onPressed,
    this.secondaryLabel,
    this.onSecondary,
    this.busy = false,
  });

  final String label;
  final VoidCallback? onPressed;
  final String? secondaryLabel;
  final VoidCallback? onSecondary;
  final bool busy;

  @override
  Widget build(BuildContext context) {
    final List<Widget> row = [];
    final String? second = secondaryLabel;
    if (second != null) {
      row.add(
        Expanded(
          child: AppButton(
            label: second,
            variant: AppButtonVariant.outline,
            expand: true,
            onPressed: onSecondary,
          ),
        ),
      );
      row.add(const SizedBox(width: AppSpacing.md));
    }
    row.add(
      Expanded(
        child: AppButton(
          label: label,
          expand: true,
          busy: busy,
          onPressed: onPressed,
        ),
      ),
    );
    return Container(
      color: AppColors.surface,
      padding: const EdgeInsets.all(AppSpacing.screen),
      child: SafeArea(top: false, child: Row(children: row)),
    );
  }
}
