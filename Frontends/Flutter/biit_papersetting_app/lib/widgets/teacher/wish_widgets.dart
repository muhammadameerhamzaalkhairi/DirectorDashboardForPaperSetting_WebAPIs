import 'package:material_ui/material_ui.dart';

import '../../theme/app_colors.dart';
import '../../theme/app_dimensions.dart';
import '../../theme/app_typography.dart';
import '../shared/app_button.dart';
import '../shared/app_text_field.dart';
import '../shared/section_card.dart';

// One saved wish. The wishlist has no API yet (gap 1).
//
// Used in: teacher wishlist.
class WishCard extends StatelessWidget {
  const WishCard({
    super.key,
    required this.text,
    required this.dateLabel,
    this.onDelete,
  });

  final String text;
  final String dateLabel;
  final VoidCallback? onDelete;

  @override
  Widget build(BuildContext context) {
    final List<Widget> row = [
      Expanded(
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Text(text, style: AppTextStyles.body),
            const SizedBox(height: AppSpacing.xxs),
            Text(dateLabel, style: AppTextStyles.caption),
          ],
        ),
      ),
    ];
    if (onDelete != null) {
      row.add(
        IconButton(
          tooltip: 'Delete wish',
          onPressed: onDelete,
          icon: const Icon(
            Icons.delete_outline,
            size: AppSizes.icon,
            color: AppColors.danger,
          ),
        ),
      );
    }
    return Padding(
      padding: const EdgeInsets.only(bottom: AppSpacing.md),
      child: SectionCard(child: Row(children: row)),
    );
  }
}

// "Add a wish" with one text box. Closes with the text, or null.
//
// Used in: teacher wishlist.
class AddWishDialog extends StatefulWidget {
  const AddWishDialog({super.key});

  @override
  State<AddWishDialog> createState() {
    return _AddWishDialogState();
  }
}

class _AddWishDialogState extends State<AddWishDialog> {
  final GlobalKey<FormState> _formKey = GlobalKey<FormState>();
  final TextEditingController _text = TextEditingController();

  @override
  void dispose() {
    _text.dispose();
    super.dispose();
  }

  void _save() {
    final FormState? form = _formKey.currentState;
    if (form != null && form.validate()) {
      Navigator.pop(context, _text.text.trim());
    }
  }

  @override
  Widget build(BuildContext context) {
    return Dialog(
      insetPadding: const EdgeInsets.all(AppSpacing.screen),
      child: SingleChildScrollView(
        padding: const EdgeInsets.all(AppSpacing.xxl),
        child: Form(
          key: _formKey,
          child: Column(
            mainAxisSize: MainAxisSize.min,
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              const Text('Add a wish', style: AppTextStyles.dialogTitle),
              const SizedBox(height: AppSpacing.lg),
              AppTextField(
                label: 'Your wish',
                hint: 'A question idea to use later',
                controller: _text,
                lines: 4,
                validator: (String? value) {
                  if (value == null || value.trim().isEmpty) {
                    return 'Write your wish first.';
                  }
                  return null;
                },
              ),
              const SizedBox(height: AppSpacing.xl),
              Row(
                children: [
                  Expanded(
                    flex: 2,
                    child: AppButton(
                      label: 'Cancel',
                      variant: AppButtonVariant.light,
                      expand: true,
                      onPressed: () {
                        Navigator.pop(context);
                      },
                    ),
                  ),
                  const SizedBox(width: AppSpacing.md),
                  Expanded(
                    flex: 3,
                    child: AppButton(
                      label: 'Add to wishlist',
                      expand: true,
                      onPressed: _save,
                    ),
                  ),
                ],
              ),
            ],
          ),
        ),
      ),
    );
  }
}
