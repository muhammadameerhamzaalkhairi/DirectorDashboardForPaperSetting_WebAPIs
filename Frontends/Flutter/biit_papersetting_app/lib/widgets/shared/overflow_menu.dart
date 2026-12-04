import 'package:material_ui/material_ui.dart';

import '../../theme/app_dimensions.dart';
import 'app_button.dart';

// One row of the "..." menu.
class MenuOption {
  const MenuOption({
    required this.value,
    required this.label,
    required this.icon,
  });

  // Value returned when this row is chosen.
  final String value;
  final String label;
  final IconData icon;
}

// Opens the small menu at the top right and returns the chosen value, or null
// when the user taps outside.
//
// Used in: home headers (Profile, Wishlist, Trash, Log out) and the paper
// workspace (Wishlist, Preview, Trash).
Future<String?> showOverflowMenu(
  BuildContext context,
  List<MenuOption> options,
) {
  return showDialog<String>(
    context: context,
    barrierColor: Colors.transparent,
    builder: (BuildContext dialogContext) {
      return OverflowMenu(
        options: options,
        onSelected: (String value) {
          Navigator.pop(dialogContext, value);
        },
      );
    },
  );
}

// The floating list of menu buttons.
class OverflowMenu extends StatelessWidget {
  const OverflowMenu({
    super.key,
    required this.options,
    required this.onSelected,
  });

  final List<MenuOption> options;
  final ValueChanged<String> onSelected;

  @override
  Widget build(BuildContext context) {
    final List<Widget> rows = [];
    for (final MenuOption option in options) {
      rows.add(
        Padding(
          padding: const EdgeInsets.all(AppSpacing.xxs),
          child: AppButton(
            label: option.label,
            icon: option.icon,
            variant: AppButtonVariant.light,
            size: AppButtonSize.medium,
            expand: true,
            onPressed: () {
              onSelected(option.value);
            },
          ),
        ),
      );
    }

    return SafeArea(
      child: Align(
        alignment: Alignment.topRight,
        child: Padding(
          padding: const EdgeInsets.only(
            top: AppSizes.bottomNavigation,
            right: AppSpacing.screen,
          ),
          child: SizedBox(
            width: AppSizes.menuWidth,
            child: Card(
              elevation: 6,
              child: Padding(
                padding: const EdgeInsets.all(AppSpacing.xxs),
                child: Column(mainAxisSize: MainAxisSize.min, children: rows),
              ),
            ),
          ),
        ),
      ),
    );
  }
}
