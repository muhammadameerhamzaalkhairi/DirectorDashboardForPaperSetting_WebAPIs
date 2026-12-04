import 'package:material_ui/material_ui.dart';

import '../../theme/app_colors.dart';
import '../../theme/app_dimensions.dart';

// The six-dot handle used to reorder items. Drag it up or left to move the
// item one place earlier, down or right to move it one place later.
//
// Used in: review question cards, question editor parts and the question
// chip strip.
class GripHandle extends StatefulWidget {
  const GripHandle({
    super.key,
    required this.onMoveEarlier,
    required this.onMoveLater,
    this.horizontal = false,
  });

  // Null when the item cannot move that way.
  final VoidCallback? onMoveEarlier;
  final VoidCallback? onMoveLater;
  // True for items in a row, false for items in a column.
  final bool horizontal;

  @override
  State<GripHandle> createState() {
    return _GripHandleState();
  }
}

class _GripHandleState extends State<GripHandle> {
  // How far the finger has moved since the drag started.
  double _distance = 0;

  void _start(DragStartDetails details) {
    _distance = 0;
  }

  void _update(DragUpdateDetails details) {
    _distance = _distance + (details.primaryDelta ?? 0);
  }

  void _end(DragEndDetails details) {
    // Very small movements are ignored.
    const double needed = 12;
    VoidCallback? move;
    if (_distance <= -needed) {
      move = widget.onMoveEarlier;
    } else if (_distance >= needed) {
      move = widget.onMoveLater;
    }
    if (move != null) {
      move();
    }
  }

  @override
  Widget build(BuildContext context) {
    const Widget dots = Padding(
      padding: EdgeInsets.all(AppSpacing.xxs),
      child: Icon(
        Icons.drag_indicator,
        size: AppSizes.iconSmall,
        color: AppColors.gripDot,
      ),
    );
    if (widget.horizontal) {
      return GestureDetector(
        behavior: HitTestBehavior.opaque,
        onHorizontalDragStart: _start,
        onHorizontalDragUpdate: _update,
        onHorizontalDragEnd: _end,
        child: dots,
      );
    }
    return GestureDetector(
      behavior: HitTestBehavior.opaque,
      onVerticalDragStart: _start,
      onVerticalDragUpdate: _update,
      onVerticalDragEnd: _end,
      child: dots,
    );
  }
}
