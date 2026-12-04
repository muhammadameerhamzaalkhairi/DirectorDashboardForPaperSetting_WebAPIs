import 'package:material_ui/material_ui.dart';

import '../../theme/app_colors.dart';
import '../../theme/app_dimensions.dart';
import '../../theme/app_typography.dart';

// The green title bar that starts a part of the widget gallery.
//
// Used in: the temporary widget gallery.
class GallerySection extends StatelessWidget {
  const GallerySection({super.key, required this.title, required this.items});

  final String title;
  final List<Widget> items;

  @override
  Widget build(BuildContext context) {
    final List<Widget> column = [
      Container(
        width: double.infinity,
        padding: const EdgeInsets.all(AppSpacing.md),
        decoration: BoxDecoration(
          color: AppColors.primary,
          borderRadius: BorderRadius.circular(AppRadius.md),
        ),
        child: Text(
          title,
          style: AppTextStyles.sectionTitle.copyWith(
            color: AppColors.onPrimary,
          ),
        ),
      ),
    ];
    column.addAll(items);
    return Padding(
      padding: const EdgeInsets.only(bottom: AppSpacing.xxl),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: column,
      ),
    );
  }
}

// A numbered caption followed by one or more widgets, so each example can be
// named during the review.
//
// Used in: the temporary widget gallery.
class GalleryItem extends StatelessWidget {
  const GalleryItem({super.key, required this.label, required this.children});

  final String label;
  final List<Widget> children;

  @override
  Widget build(BuildContext context) {
    final List<Widget> column = [
      Padding(
        padding: const EdgeInsets.only(
          top: AppSpacing.xl,
          bottom: AppSpacing.xs,
        ),
        child: Text(
          label,
          style: AppTextStyles.label.copyWith(color: AppColors.textSecondary),
        ),
      ),
    ];
    for (final Widget child in children) {
      column.add(
        Padding(
          padding: const EdgeInsets.only(bottom: AppSpacing.xs),
          child: child,
        ),
      );
    }
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: column,
    );
  }
}
