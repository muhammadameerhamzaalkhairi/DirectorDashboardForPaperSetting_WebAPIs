import 'package:material_ui/material_ui.dart';

import '../../theme/app_dimensions.dart';
import '../../theme/app_typography.dart';
import 'app_button.dart';
import 'profile_widgets.dart';

// The body of a profile tab: green card, "Preference & Settings" rows and
// "Sign Out from Portal".
//
// Used in: the Profile tab of every role.
class ProfileView extends StatelessWidget {
  const ProfileView({
    super.key,
    required this.name,
    required this.designation,
    required this.department,
    required this.onEdit,
    required this.menu,
    required this.onSignOut,
    this.photo,
  });

  final String name;
  final String designation;
  final String department;
  final VoidCallback onEdit;
  // The settings rows of this role.
  final List<MenuTile> menu;
  final VoidCallback onSignOut;
  final ImageProvider? photo;

  @override
  Widget build(BuildContext context) {
    final List<Widget> items = [
      ProfileCard(
        name: name,
        designation: designation,
        department: department,
        photo: photo,
        onEdit: onEdit,
      ),
      const SizedBox(height: AppSpacing.xxl),
      const Text('Preference & Settings', style: AppTextStyles.sectionTitle),
    ];
    for (final MenuTile tile in menu) {
      items.add(const SizedBox(height: AppSpacing.md));
      items.add(tile);
    }
    items.add(const SizedBox(height: AppSpacing.lg));
    items.add(
      AppButton(
        label: 'Sign Out from Portal',
        variant: AppButtonVariant.dangerSoft,
        expand: true,
        onPressed: onSignOut,
      ),
    );
    return ListView(
      padding: const EdgeInsets.all(AppSpacing.screen),
      children: items,
    );
  }
}
