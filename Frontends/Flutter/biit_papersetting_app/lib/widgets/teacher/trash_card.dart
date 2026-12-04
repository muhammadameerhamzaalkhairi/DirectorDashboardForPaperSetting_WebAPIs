import 'package:material_ui/material_ui.dart';

import '../../theme/app_dimensions.dart';
import '../../theme/app_typography.dart';
import '../shared/app_button.dart';
import '../shared/section_card.dart';

// A deleted question that can be restored.
//
// Used in: teacher trash.
class TrashCard extends StatelessWidget {
  const TrashCard({
    super.key,
    required this.title,
    required this.text,
    required this.deletedLabel,
    required this.onRestore,
    this.busy = false,
  });

  final String title;
  final String text;
  final String deletedLabel;
  // Null hides "Restore" (only the setter restores).
  final VoidCallback? onRestore;
  final bool busy;

  @override
  Widget build(BuildContext context) {
    return Padding(
      padding: const EdgeInsets.only(bottom: AppSpacing.md),
      child: SectionCard(
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Text(title, style: AppTextStyles.cardTitle),
            const SizedBox(height: AppSpacing.xxs),
            Text(
              text,
              maxLines: 3,
              overflow: TextOverflow.ellipsis,
              style: AppTextStyles.body,
            ),
            const SizedBox(height: AppSpacing.md),
            Row(
              children: [
                Expanded(
                  child: Text(deletedLabel, style: AppTextStyles.caption),
                ),
                _restoreButton(),
              ],
            ),
          ],
        ),
      ),
    );
  }

  Widget _restoreButton() {
    if (onRestore == null) {
      return const SizedBox();
    }
    return AppButton(
      label: 'Restore',
      icon: Icons.restore,
      size: AppButtonSize.small,
      busy: busy,
      onPressed: onRestore,
    );
  }
}
