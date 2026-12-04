import 'package:material_ui/material_ui.dart';

import '../../theme/app_colors.dart';
import '../../theme/app_dimensions.dart';
import '../../theme/app_shadows.dart';
import '../../theme/app_typography.dart';

// The green card on every home screen showing the current exam session.
// - Give receivedCount and totalCount to show submission progress.
// - Give onOpenDirector to show the Acting Director button.
// - A null sessionLabel means no current exam has been confirmed yet.
//
// Used in: Data Cell, Teacher, HOD, Director and Acting Director homes.
class SessionHeroCard extends StatelessWidget {
  const SessionHeroCard({
    super.key,
    required this.sessionLabel,
    this.receivedCount,
    this.totalCount,
    this.onOpenDirector,
  });

  final String? sessionLabel;
  final int? receivedCount;
  final int? totalCount;
  final VoidCallback? onOpenDirector;

  @override
  Widget build(BuildContext context) {
    final String label = sessionLabel ?? 'Not set yet';

    // ---------- Left panel: current session ----------
    final Widget session = _panel(
      color: AppColors.onPrimaryFill,
      child: Row(
        children: [
          Expanded(
            child: Column(
              mainAxisAlignment: MainAxisAlignment.center,
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Text('Current Session', style: _small()),
                // A long session name shrinks a little instead of being cut.
                FittedBox(
                  fit: BoxFit.scaleDown,
                  child: Text(
                    label,
                    style: AppTextStyles.buttonSmall.copyWith(
                      color: AppColors.onPrimary,
                      fontWeight: FontWeight.w700,
                    ),
                  ),
                ),
              ],
            ),
          ),
          const SizedBox(width: AppSpacing.xs),
          _statusDot(sessionLabel != null),
        ],
      ),
    );

    final List<Widget> top = [Expanded(child: session)];

    // ---------- Right panel: submission progress ----------
    final int? received = receivedCount;
    final int? total = totalCount;
    if (received != null && total != null) {
      double progress = 0;
      if (total > 0) {
        progress = received / total;
      }
      final int waiting = total - received;
      top.add(const SizedBox(width: AppSpacing.md));
      top.add(
        Expanded(
          child: _panel(
            color: AppColors.primaryPanel,
            child: Column(
              mainAxisAlignment: MainAxisAlignment.center,
              children: [
                Row(
                  children: [
                    Expanded(
                      child: Text(
                        '$waiting Papers awaiting submission',
                        maxLines: 2,
                        style: _small(),
                      ),
                    ),
                    Text('$received/$total', style: _small()),
                  ],
                ),
                const SizedBox(height: AppSpacing.xxs),
                LinearProgressIndicator(
                  value: progress,
                  color: AppColors.onPrimary,
                  backgroundColor: AppColors.primary,
                  borderRadius: BorderRadius.circular(AppRadius.pill),
                ),
              ],
            ),
          ),
        ),
      );
    }

    final List<Widget> body = [Row(children: top)];

    // ---------- Acting Director entry ----------
    if (onOpenDirector != null) {
      body.add(const SizedBox(height: AppSpacing.xs));
      body.add(
        SizedBox(
          width: double.infinity,
          child: ElevatedButton(
            onPressed: onOpenDirector,
            style: ElevatedButton.styleFrom(
              minimumSize: const Size(0, AppSizes.buttonSmall),
              textStyle: AppTextStyles.buttonSmall.copyWith(
                fontWeight: FontWeight.w700,
              ),
              side: const BorderSide(color: AppColors.actingAccent, width: 2),
              shape: const StadiumBorder(),
            ),
            child: const Row(
              mainAxisAlignment: MainAxisAlignment.center,
              children: [
                Flexible(
                  child: Text(
                    'Open Director’s Dashboard',
                    overflow: TextOverflow.ellipsis,
                  ),
                ),
                SizedBox(width: AppSpacing.lg),
                Icon(Icons.arrow_forward, size: AppSizes.iconSmall),
              ],
            ),
          ),
        ),
      );
    }

    return Container(
      padding: const EdgeInsets.all(AppSpacing.md),
      decoration: BoxDecoration(
        color: AppColors.primary,
        borderRadius: BorderRadius.circular(AppRadius.sheet),
        boxShadow: AppShadows.hero,
      ),
      child: Column(children: body),
    );
  }

  // Rounded inner panel of the card. Both panels have the same height.
  Widget _panel({required Color color, required Widget child}) {
    return Container(
      height: AppSizes.heroPanel,
      padding: const EdgeInsets.symmetric(horizontal: AppSpacing.sm),
      decoration: BoxDecoration(
        color: color,
        borderRadius: BorderRadius.circular(AppRadius.lg),
      ),
      child: child,
    );
  }

  TextStyle _small() {
    return AppTextStyles.badge.copyWith(
      color: AppColors.onPrimary,
      fontSize: 9,
    );
  }

  // Green dot when a session is active, grey when there is none.
  Widget _statusDot(bool active) {
    Color dot = AppColors.successText;
    if (!active) {
      dot = AppColors.textInactive;
    }
    return Container(
      width: AppSpacing.xxl,
      height: AppSpacing.xxl,
      alignment: Alignment.center,
      decoration: const BoxDecoration(
        color: AppColors.sessionRing,
        shape: BoxShape.circle,
      ),
      child: Container(
        width: AppSpacing.md,
        height: AppSpacing.md,
        decoration: BoxDecoration(color: dot, shape: BoxShape.circle),
      ),
    );
  }
}
