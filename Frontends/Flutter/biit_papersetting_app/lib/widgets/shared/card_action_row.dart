import 'package:material_ui/material_ui.dart';

import '../../theme/app_dimensions.dart';
import 'app_button.dart';
import 'circle_icon_button.dart';

// One button inside an expanded course card.
class CardAction {
  const CardAction(this.label, this.onPressed, {this.icon});

  final String label;
  final VoidCallback? onPressed;
  // Shown after the label, for example an arrow.
  final IconData? icon;
}

// The buttons of an expanded course card: an optional round "i" button and
// one or more actions.
// - Teacher: i, CLO, Topics, Workspace.
// - Director and HOD: i, Review.
// - Data Cell: Submit. Archive: View.
//
// Used in: the expanded CourseCard of every role.
class CardActionRow extends StatelessWidget {
  const CardActionRow({super.key, required this.actions, this.onInfo});

  final List<CardAction> actions;
  final VoidCallback? onInfo;

  @override
  Widget build(BuildContext context) {
    final List<Widget> row = [];
    if (onInfo != null) {
      row.add(
        CircleIconButton(
          icon: Icons.info_outline,
          tooltip: 'Course details',
          onPressed: onInfo,
          size: AppSizes.button,
          outlined: true,
        ),
      );
    }

    // With three or more actions they share the width; fewer sit on the right.
    final bool shareWidth = actions.length >= 3;
    for (final CardAction action in actions) {
      final Widget button = AppButton(
        label: action.label,
        onPressed: action.onPressed,
        trailingIcon: action.icon,
        size: AppButtonSize.medium,
        expand: shareWidth,
        tight: shareWidth,
      );
      if (row.isNotEmpty) {
        row.add(const SizedBox(width: AppSpacing.xs));
      }
      if (shareWidth) {
        // Longer labels, and a button with an icon, get more room.
        int flex = action.label.length + 3;
        if (action.icon != null) {
          flex = flex + 3;
        }
        row.add(Expanded(flex: flex, child: button));
      } else {
        row.add(button);
      }
    }
    return Row(mainAxisAlignment: MainAxisAlignment.end, children: row);
  }
}
