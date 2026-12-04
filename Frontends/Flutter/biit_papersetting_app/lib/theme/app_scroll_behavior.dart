import 'package:flutter/gestures.dart';
import 'package:material_ui/material_ui.dart';

// In Chrome on a computer, wide tables and tab rows can also be dragged
// sideways with the mouse, like a finger on a phone.
class AppScrollBehavior extends MaterialScrollBehavior {
  const AppScrollBehavior();

  @override
  Set<PointerDeviceKind> get dragDevices {
    return {
      PointerDeviceKind.touch,
      PointerDeviceKind.mouse,
      PointerDeviceKind.trackpad,
      PointerDeviceKind.stylus,
    };
  }
}
