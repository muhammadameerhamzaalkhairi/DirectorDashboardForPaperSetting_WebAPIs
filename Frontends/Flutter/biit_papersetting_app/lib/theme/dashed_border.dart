import 'dart:ui';

import 'package:material_ui/material_ui.dart';

import 'app_colors.dart';
import 'app_dimensions.dart';

// A dashed outline, used by the upload area and the "Add Part" button.
// Flutter has no built-in dashed border, so this shape draws the dashes.
// Use it with: ShapeDecoration(shape: const DashedBorder()).
class DashedBorder extends ShapeBorder {
  const DashedBorder({
    this.color = AppColors.primary,
    this.radius = AppRadius.lg,
    this.strokeWidth = 1.5,
    this.dashLength = 6,
    this.gapLength = 4,
  });

  final Color color;
  final double radius;
  final double strokeWidth;
  final double dashLength;
  final double gapLength;

  @override
  EdgeInsetsGeometry get dimensions {
    return EdgeInsets.all(strokeWidth);
  }

  @override
  Path getOuterPath(Rect rect, {TextDirection? textDirection}) {
    final Path path = Path();
    path.addRRect(RRect.fromRectAndRadius(rect, Radius.circular(radius)));
    return path;
  }

  @override
  Path getInnerPath(Rect rect, {TextDirection? textDirection}) {
    return getOuterPath(rect.deflate(strokeWidth));
  }

  @override
  void paint(Canvas canvas, Rect rect, {TextDirection? textDirection}) {
    final Paint paint = Paint();
    paint.color = color;
    paint.style = PaintingStyle.stroke;
    paint.strokeWidth = strokeWidth;
    final Path outline = getOuterPath(rect.deflate(strokeWidth / 2));

    // Walk along the outline: draw one dash, skip one gap, and repeat.
    for (final PathMetric metric in outline.computeMetrics()) {
      double distance = 0;
      while (distance < metric.length) {
        canvas.drawPath(
          metric.extractPath(distance, distance + dashLength),
          paint,
        );
        distance = distance + dashLength + gapLength;
      }
    }
  }

  @override
  ShapeBorder scale(double t) {
    return DashedBorder(
      color: color,
      radius: radius * t,
      strokeWidth: strokeWidth * t,
      dashLength: dashLength * t,
      gapLength: gapLength * t,
    );
  }
}
