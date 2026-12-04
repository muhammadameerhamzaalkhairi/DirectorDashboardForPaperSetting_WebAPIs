import 'package:material_ui/material_ui.dart';

import '../../theme/app_colors.dart';
import '../../theme/app_dimensions.dart';
import '../../theme/app_shadows.dart';
import '../../theme/app_typography.dart';
import 'app_avatar.dart';
import 'app_button.dart';
import 'circle_icon_button.dart';

// The green card at the top of a profile screen.
//
// Used in: the profile screen of every role.
class ProfileCard extends StatelessWidget {
  const ProfileCard({
    super.key,
    required this.name,
    required this.designation,
    required this.department,
    required this.onEdit,
    this.photo,
  });

  final String name;
  final String designation;
  final String department;
  final VoidCallback onEdit;
  final ImageProvider? photo;

  @override
  Widget build(BuildContext context) {
    return Container(
      width: double.infinity,
      padding: const EdgeInsets.all(AppSpacing.xl),
      decoration: BoxDecoration(
        color: AppColors.primary,
        borderRadius: BorderRadius.circular(AppRadius.lg),
        boxShadow: AppShadows.card,
      ),
      child: Card(
        color: Colors.transparent,
        child: Column(
          children: [
            AppAvatar(name: name, photo: photo, size: AppSizes.avatarLarge),
            const SizedBox(height: AppSpacing.md),
            Text(
              name,
              textAlign: TextAlign.center,
              style: AppTextStyles.dialogTitle.copyWith(
                color: AppColors.onPrimary,
              ),
            ),
            Text(
              designation,
              textAlign: TextAlign.center,
              style: AppTextStyles.menuItem.copyWith(
                color: AppColors.onPrimary,
              ),
            ),
            Text(
              department,
              textAlign: TextAlign.center,
              style: AppTextStyles.bodySmall.copyWith(
                color: AppColors.onPrimarySoft,
              ),
            ),
            TextLinkButton(
              label: 'Edit',
              icon: Icons.edit_outlined,
              color: AppColors.onPrimary,
              onPressed: onEdit,
            ),
          ],
        ),
      ),
    );
  }
}

// The large photo with a camera button on the edit profile screen.
// canRemove shows the "remove photo" icon instead of the camera.
//
// Used in: edit profile of every role.
class EditablePhoto extends StatelessWidget {
  const EditablePhoto({
    super.key,
    required this.name,
    required this.onPressed,
    this.photo,
    this.canRemove = false,
    this.busy = false,
  });

  final String name;
  final VoidCallback onPressed;
  final ImageProvider? photo;
  final bool canRemove;
  // Shows a spinner while the photo uploads.
  final bool busy;

  @override
  Widget build(BuildContext context) {
    IconData icon = Icons.photo_camera_outlined;
    String tooltip = 'Change photo';
    if (canRemove) {
      icon = Icons.no_photography_outlined;
      tooltip = 'Remove photo';
    }
    VoidCallback? action = onPressed;
    if (busy) {
      action = null;
    }
    final List<Widget> layers = [
      AppAvatar(name: name, photo: photo, size: AppSizes.avatarLarge + 10),
      CircleIconButton(
        icon: icon,
        tooltip: tooltip,
        onPressed: action,
        size: AppSizes.buttonSmall,
      ),
    ];
    if (busy) {
      layers.add(
        const SizedBox(
          width: AppSizes.avatarLarge + 10,
          height: AppSizes.avatarLarge + 10,
          child: CircularProgressIndicator(),
        ),
      );
    }
    return Center(
      child: Stack(alignment: Alignment.bottomRight, children: layers),
    );
  }
}

// A settings row with an icon, a label and an arrow.
//
// Used in: profile screens (Notifications, Session Settings, Role Handover).
class MenuTile extends StatelessWidget {
  const MenuTile({
    super.key,
    required this.icon,
    required this.label,
    required this.onTap,
  });

  final IconData icon;
  final String label;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    return Container(
      margin: const EdgeInsets.only(bottom: AppSpacing.md),
      decoration: BoxDecoration(
        borderRadius: BorderRadius.circular(AppRadius.lg),
        boxShadow: AppShadows.panel,
      ),
      child: Card(
        child: ListTile(
          leading: Icon(icon, size: AppSizes.icon, color: AppColors.primary),
          title: Text(label, style: AppTextStyles.menuItem),
          trailing: const Icon(
            Icons.chevron_right,
            size: AppSizes.icon,
            color: AppColors.textSecondary,
          ),
          onTap: onTap,
        ),
      ),
    );
  }
}
