import 'package:material_ui/material_ui.dart';

import '../../theme/app_colors.dart';
import '../../theme/app_dimensions.dart';
import '../../theme/app_typography.dart';
import 'app_avatar.dart';
import 'circle_icon_button.dart';

// Header of an inner screen or tab: a back button or the BIIT logo, a title,
// an optional second line and optional buttons on the right.
//
// Used in: import, preview, profile, notifications, workspace, editor,
// wishlist, trash, archive, courses, handover, assign and CLO rule screens.
class ScreenHeader extends StatelessWidget {
  const ScreenHeader({
    super.key,
    required this.title,
    this.subtitle,
    this.onBack,
    this.showLogo = false,
    this.highlight = false,
    this.actions = const [],
  });

  final String title;
  final String? subtitle;
  // Shows the round back button when given.
  final VoidCallback? onBack;
  // Shows the BIIT seal (used by the main tabs).
  final bool showLogo;
  // Green title, as on the import screens.
  final bool highlight;
  final List<Widget> actions;

  @override
  Widget build(BuildContext context) {
    final List<Widget> row = [];

    if (onBack != null) {
      row.add(
        CircleIconButton(
          icon: Icons.chevron_left,
          tooltip: 'Back',
          onPressed: onBack,
        ),
      );
      row.add(const SizedBox(width: AppSpacing.md));
    } else if (showLogo) {
      row.add(
        Image.asset(
          'assets/images/logo.png',
          width: AppSizes.headerLogo,
          height: AppSizes.headerLogo,
        ),
      );
      row.add(const SizedBox(width: AppSpacing.md));
    }

    TextStyle titleStyle = AppTextStyles.screenTitle;
    if (highlight) {
      titleStyle = titleStyle.copyWith(color: AppColors.primary);
    }
    final List<Widget> titles = [
      Text(
        title,
        maxLines: 1,
        overflow: TextOverflow.ellipsis,
        style: titleStyle,
      ),
    ];
    final String? second = subtitle;
    if (second != null) {
      titles.add(
        Text(
          second,
          maxLines: 1,
          overflow: TextOverflow.ellipsis,
          style: AppTextStyles.button.copyWith(color: AppColors.textSecondary),
        ),
      );
    }
    row.add(
      Expanded(
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: titles,
        ),
      ),
    );

    for (final Widget action in actions) {
      row.add(const SizedBox(width: AppSpacing.xs));
      row.add(action);
    }

    return Padding(
      padding: const EdgeInsets.symmetric(
        horizontal: AppSpacing.screen,
        vertical: AppSpacing.md,
      ),
      child: Row(children: row),
    );
  }
}

// Header of a home screen: photo, name, role, notification bell and menu.
// When onExit is given, an amber "EXIT" pill is shown (Acting Director).
//
// Used in: the home screen of every role.
class UserHeader extends StatelessWidget {
  const UserHeader({
    super.key,
    required this.name,
    required this.role,
    required this.onNotifications,
    required this.onMore,
    this.photo,
    this.hasUnread = false,
    this.onExit,
  });

  final String name;
  final String role;
  final VoidCallback onNotifications;
  final VoidCallback onMore;
  final ImageProvider? photo;
  final bool hasUnread;
  final VoidCallback? onExit;

  @override
  Widget build(BuildContext context) {
    final List<Widget> row = [];

    if (onExit != null) {
      row.add(
        ElevatedButton(
          onPressed: onExit,
          style: ElevatedButton.styleFrom(
            backgroundColor: AppColors.actingAccent,
            foregroundColor: AppColors.onActingAccent,
            minimumSize: const Size(0, AppSizes.buttonSmall),
            padding: const EdgeInsets.symmetric(horizontal: AppSpacing.md),
            textStyle: AppTextStyles.buttonSmall.copyWith(
              fontWeight: FontWeight.w700,
            ),
            shape: const StadiumBorder(),
          ),
          child: const Row(
            mainAxisSize: MainAxisSize.min,
            children: [
              Icon(Icons.arrow_back, size: AppSizes.iconSmall),
              SizedBox(width: AppSpacing.xxs),
              Text('EXIT'),
            ],
          ),
        ),
      );
      row.add(const SizedBox(width: AppSpacing.md));
    }

    row.add(AppAvatar(name: name, photo: photo));
    row.add(const SizedBox(width: AppSpacing.md));
    row.add(
      Expanded(
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            // Long names are cut off with "..." instead of wrapping.
            Text(
              name,
              maxLines: 1,
              overflow: TextOverflow.ellipsis,
              style: AppTextStyles.userName,
            ),
            Text(
              role,
              maxLines: 1,
              overflow: TextOverflow.ellipsis,
              style: AppTextStyles.userRole,
            ),
          ],
        ),
      ),
    );
    row.add(
      CircleIconButton(
        icon: Icons.notifications_none,
        tooltip: 'Notifications',
        onPressed: onNotifications,
        showDot: hasUnread,
      ),
    );
    row.add(const SizedBox(width: AppSpacing.sm));
    row.add(
      CircleIconButton(
        icon: Icons.more_horiz,
        tooltip: 'More options',
        onPressed: onMore,
        color: AppColors.textPrimary,
      ),
    );

    return Padding(
      padding: const EdgeInsets.symmetric(
        horizontal: AppSpacing.screen,
        vertical: AppSpacing.md,
      ),
      child: Row(children: row),
    );
  }
}
