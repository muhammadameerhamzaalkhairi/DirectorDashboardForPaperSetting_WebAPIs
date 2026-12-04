import 'package:material_ui/material_ui.dart';

// Drop shadows copied from the Figma effects (offset, blur and opacity).
class AppShadows {
  AppShadows._();

  // Login inputs and the "Sign in" button (black 25%).
  static const List<BoxShadow> field = [
    BoxShadow(color: Color(0x40000000), offset: Offset(0, 4), blurRadius: 10),
  ];

  // Cards inside forms (black 8%).
  static const List<BoxShadow> card = [
    BoxShadow(color: Color(0x14000000), offset: Offset(0, 4), blurRadius: 10),
  ];

  // Settings rows and tabbed section cards (black 10%).
  static const List<BoxShadow> panel = [
    BoxShadow(color: Color(0x1A000000), offset: Offset(0, 2), blurRadius: 8),
  ];

  // Round back and menu buttons (black 10%).
  static const List<BoxShadow> headerButton = [
    BoxShadow(color: Color(0x1A000000), offset: Offset(0, 2), blurRadius: 4),
  ];

  // Green "Current Session" hero card (black 13%).
  static const List<BoxShadow> hero = [
    BoxShadow(color: Color(0x21000000), offset: Offset(0, 12), blurRadius: 28),
  ];

  // Bottom navigation bar: the shadow points upwards (black 7%).
  static const List<BoxShadow> bottomNavigation = [
    BoxShadow(color: Color(0x12000000), offset: Offset(0, -4), blurRadius: 20),
  ];

  // Centered dialogs (black 10%).
  static const List<BoxShadow> dialog = [
    BoxShadow(color: Color(0x1A000000), offset: Offset(0, 16), blurRadius: 40),
  ];
}
