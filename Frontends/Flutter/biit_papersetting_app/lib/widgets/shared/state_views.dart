import 'package:material_ui/material_ui.dart';

import '../../theme/app_colors.dart';
import '../../theme/app_dimensions.dart';
import '../../theme/app_typography.dart';
import 'app_button.dart';

// Shown while data is loading.
//
// Used in: every screen and sheet that calls the API.
class LoadingView extends StatelessWidget {
  const LoadingView({super.key, this.message = 'Loading...'});

  final String message;

  @override
  Widget build(BuildContext context) {
    return Center(
      child: Padding(
        padding: const EdgeInsets.all(AppSpacing.xxl),
        child: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            const CircularProgressIndicator(),
            const SizedBox(height: AppSpacing.md),
            Text(
              message,
              textAlign: TextAlign.center,
              style: AppTextStyles.body.copyWith(
                color: AppColors.textSecondary,
              ),
            ),
          ],
        ),
      ),
    );
  }
}

// Shown when a list has no items. An action button is optional.
//
// Used in: every list (courses, questions, archive, wishlist, trash,
// notifications, handovers and search results).
class EmptyState extends StatelessWidget {
  const EmptyState({
    super.key,
    required this.title,
    required this.message,
    this.icon = Icons.inbox_outlined,
    this.actionLabel,
    this.onAction,
  });

  final String title;
  final String message;
  final IconData icon;
  final String? actionLabel;
  final VoidCallback? onAction;

  @override
  Widget build(BuildContext context) {
    final List<Widget> column = [
      CircleAvatar(
        radius: AppSizes.avatarLarge / 2.5,
        backgroundColor: AppColors.background,
        child: Icon(icon, size: AppSpacing.xxl + 8, color: AppColors.gripDot),
      ),
      const SizedBox(height: AppSpacing.lg),
      Text(
        title,
        textAlign: TextAlign.center,
        style: AppTextStyles.sectionTitle,
      ),
      const SizedBox(height: AppSpacing.xs),
      Text(
        message,
        textAlign: TextAlign.center,
        style: AppTextStyles.body.copyWith(color: AppColors.textSecondary),
      ),
    ];
    final String? label = actionLabel;
    if (label != null) {
      column.add(const SizedBox(height: AppSpacing.lg));
      column.add(
        AppButton(
          label: label,
          onPressed: onAction,
          size: AppButtonSize.medium,
        ),
      );
    }
    return Container(
      width: double.infinity,
      padding: const EdgeInsets.all(AppSpacing.xxl),
      decoration: BoxDecoration(
        color: AppColors.surface,
        borderRadius: BorderRadius.circular(AppRadius.xl),
        border: Border.all(color: AppColors.border),
      ),
      child: Column(mainAxisSize: MainAxisSize.min, children: column),
    );
  }
}

// Shown when loading failed. offline: true is for "server not reachable".
//
// Used in: every screen and sheet that calls the API.
class ErrorState extends StatelessWidget {
  const ErrorState({
    super.key,
    required this.message,
    required this.onRetry,
    this.offline = false,
  });

  final String message;
  final VoidCallback onRetry;
  final bool offline;

  @override
  Widget build(BuildContext context) {
    String title = 'Something went wrong';
    IconData icon = Icons.error_outline;
    if (offline) {
      title = 'Cannot reach the server';
      icon = Icons.wifi_off;
    }
    return EmptyState(
      icon: icon,
      title: title,
      message: message,
      actionLabel: 'Try again',
      onAction: onRetry,
    );
  }
}

// Shown when the user may not open a page, or the session has ended.
//
// Used in: every role screen when the API answers 401 or 403.
class PermissionState extends StatelessWidget {
  const PermissionState({
    super.key,
    required this.onAction,
    this.sessionExpired = false,
  });

  final VoidCallback onAction;
  final bool sessionExpired;

  @override
  Widget build(BuildContext context) {
    if (sessionExpired) {
      return EmptyState(
        icon: Icons.lock_clock_outlined,
        title: 'Session ended',
        message: 'Sign in again to continue.',
        actionLabel: 'Sign in',
        onAction: onAction,
      );
    }
    return EmptyState(
      icon: Icons.lock_outline,
      title: 'Not available',
      message: 'Your current role cannot open this page.',
      actionLabel: 'Go back',
      onAction: onAction,
    );
  }
}
