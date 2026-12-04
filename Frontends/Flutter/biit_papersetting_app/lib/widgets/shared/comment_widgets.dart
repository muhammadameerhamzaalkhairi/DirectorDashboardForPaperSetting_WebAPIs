import 'package:material_ui/material_ui.dart';

import '../../theme/app_colors.dart';
import '../../theme/app_dimensions.dart';
import '../../theme/app_typography.dart';
import 'app_avatar.dart';
import 'app_button.dart';
import 'app_text_field.dart';

// One comment with the author's initials, role and age.
//
// Used in: comments sheet, question editor "Comments" tab and review.
class CommentTile extends StatelessWidget {
  const CommentTile({
    super.key,
    required this.author,
    required this.roleAndTime,
    required this.text,
    this.onReply,
    this.onAcknowledge,
  });

  final String author;
  // For example "Director • 1d ago".
  final String roleAndTime;
  final String text;
  final VoidCallback? onReply;
  // Shows the "OK" button used to acknowledge Director feedback.
  final VoidCallback? onAcknowledge;

  @override
  Widget build(BuildContext context) {
    final List<Widget> column = [
      Row(
        children: [
          Flexible(child: Text(author, style: AppTextStyles.cardTitle)),
          const SizedBox(width: AppSpacing.xs),
          Text(roleAndTime, style: AppTextStyles.caption),
        ],
      ),
      Text(text, style: AppTextStyles.body),
    ];
    if (onReply != null) {
      column.add(TextLinkButton(label: 'Reply', onPressed: onReply));
    }
    if (onAcknowledge != null) {
      column.add(const SizedBox(height: AppSpacing.md));
      column.add(
        AppButton(
          label: 'OK',
          size: AppButtonSize.medium,
          onPressed: onAcknowledge,
        ),
      );
      column.add(const SizedBox(height: AppSpacing.xxs));
      column.add(
        Text(
          'Tap OK to acknowledge this feedback.',
          style: AppTextStyles.note.copyWith(fontWeight: FontWeight.w700),
        ),
      );
    }

    return Padding(
      padding: const EdgeInsets.only(bottom: AppSpacing.lg),
      child: Row(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          AppAvatar(
            name: author,
            fill: AppColors.primary,
            textColor: AppColors.onPrimary,
          ),
          const SizedBox(width: AppSpacing.md),
          Expanded(
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: column,
            ),
          ),
        ],
      ),
    );
  }
}

// A text box with a Send button. The Send button is disabled while sending.
//
// Used in: comments sheet and review question cards.
class CommentComposer extends StatelessWidget {
  const CommentComposer({
    super.key,
    required this.controller,
    required this.onSend,
    this.hint = 'Add a comment...',
    this.busy = false,
    this.errorText,
  });

  final TextEditingController controller;
  final VoidCallback onSend;
  final String hint;
  final bool busy;
  final String? errorText;

  @override
  Widget build(BuildContext context) {
    return Row(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Expanded(
          child: AppTextField(
            controller: controller,
            hint: hint,
            enabled: !busy,
            errorText: errorText,
          ),
        ),
        const SizedBox(width: AppSpacing.xs),
        AppButton(
          label: 'Send',
          size: AppButtonSize.medium,
          busy: busy,
          onPressed: onSend,
        ),
      ],
    );
  }
}

// A quiet bordered note, such as "Comments are visible to the submitting
// teacher."
//
// Used in: comments sheet and similarity report.
class InfoNote extends StatelessWidget {
  const InfoNote({super.key, required this.text});

  final String text;

  @override
  Widget build(BuildContext context) {
    return Container(
      width: double.infinity,
      padding: const EdgeInsets.all(AppSpacing.md),
      decoration: BoxDecoration(
        borderRadius: BorderRadius.circular(AppRadius.input),
        border: Border.all(color: AppColors.border),
      ),
      child: Row(
        children: [
          const Icon(
            Icons.info_outline,
            size: AppSizes.iconSmall,
            color: AppColors.textSecondary,
          ),
          const SizedBox(width: AppSpacing.xs),
          Expanded(child: Text(text, style: AppTextStyles.note)),
        ],
      ),
    );
  }
}
