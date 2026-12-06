import 'package:material_ui/material_ui.dart';

import '../../theme/app_colors.dart';
import '../../theme/app_dimensions.dart';
import '../../theme/app_typography.dart';
import '../shared/app_button.dart';
import '../shared/app_text_field.dart';
import '../shared/comment_widgets.dart';
import '../shared/editor_toolbar.dart';
import '../shared/grip_handle.dart';
import '../shared/question_content.dart';
import '../shared/section_card.dart';
import '../shared/status_badge.dart';

// What the reviewer is doing with one question.
enum ReviewCardMode { viewing, editing, commenting }

// A question in the review sheet. The screen keeps the mode and controllers.
//
// Used in: Director, Acting Director and HOD paper review.
class ReviewQuestionCard extends StatelessWidget {
  const ReviewQuestionCard({
    super.key,
    required this.numberLabel,
    required this.content,
    required this.createdBy,
    this.mode = ReviewCardMode.viewing,
    this.onMoveUp,
    this.onMoveDown,
    this.onComment,
    this.onEdit,
    this.onDelete,
    this.editController,
    this.onCancelEdit,
    this.onSaveEdit,
    this.commentController,
    this.onSendComment,
    this.busy = false,
    this.errorText,
    this.media,
    this.feedback = const [],
  });

  final String numberLabel;
  final QuestionContent content;
  final String createdBy;
  final ReviewCardMode mode;
  final VoidCallback? onMoveUp;
  final VoidCallback? onMoveDown;
  // Null hides the matching icon (not allowed for this role or state).
  final VoidCallback? onComment;
  final VoidCallback? onEdit;
  final VoidCallback? onDelete;
  // Needed in editing mode.
  final TextEditingController? editController;
  final VoidCallback? onCancelEdit;
  final VoidCallback? onSaveEdit;
  // Needed in commenting mode.
  final TextEditingController? commentController;
  final VoidCallback? onSendComment;
  final bool busy;
  final String? errorText;
  // The question's images, shown under its text.
  final Widget? media;
  // Feedback already written on this question.
  final List<Widget> feedback;

  @override
  Widget build(BuildContext context) {
    // ---------- Title line ----------
    final List<Widget> title = [];
    if (onMoveUp != null || onMoveDown != null) {
      title.add(GripHandle(onMoveEarlier: onMoveUp, onMoveLater: onMoveDown));
    }
    title.add(Text(numberLabel, style: AppTextStyles.sectionTitle));
    title.add(const Spacer());
    if (mode == ReviewCardMode.editing) {
      title.add(const StatusBadge(label: 'Editing', tone: StatusTone.success));
    } else if (mode == ReviewCardMode.commenting) {
      title.add(
        const StatusBadge(label: 'Writing Comment', tone: StatusTone.success),
      );
    }
    if (onComment != null) {
      title.add(
        _icon(
          Icons.chat_bubble_outline,
          'Comment',
          AppColors.textPrimary,
          onComment,
        ),
      );
    }
    if (onEdit != null && mode != ReviewCardMode.editing) {
      title.add(
        _icon(Icons.edit_outlined, 'Edit', AppColors.textPrimary, onEdit),
      );
    }
    if (onDelete != null) {
      title.add(
        _icon(Icons.delete_outline, 'Delete', AppColors.danger, onDelete),
      );
    }

    // ---------- Body ----------
    final List<Widget> column = [Row(children: title)];
    final TextEditingController? edit = editController;
    if (mode == ReviewCardMode.editing && edit != null) {
      column.add(
        AppTextField(
          label: 'QUESTION',
          controller: edit,
          lines: 6,
          enabled: !busy,
          errorText: errorText,
        ),
      );
      column.add(const SizedBox(height: AppSpacing.md));
    }
    if (mode == ReviewCardMode.editing && edit != null) {
      // The text box above replaces the read-only question text.
      column.add(content.withoutText());
    } else {
      column.add(content);
    }
    final Widget? attached = media;
    if (attached != null) {
      column.add(const SizedBox(height: AppSpacing.md));
      column.add(attached);
    }
    column.add(const SizedBox(height: AppSpacing.xs));
    column.add(Text('Created By: $createdBy', style: AppTextStyles.caption));
    column.addAll(feedback);

    if (mode == ReviewCardMode.editing) {
      column.add(const SizedBox(height: AppSpacing.md));
      column.add(
        EditorToolbar(
          enabledTools: const {},
          onTool: (EditorTool tool) {
            // No tool is enabled while the Director edits question text.
          },
        ),
      );
      column.add(const SizedBox(height: AppSpacing.md));
      column.add(
        Row(
          mainAxisAlignment: MainAxisAlignment.end,
          children: [
            AppButton(
              label: 'Cancel',
              variant: AppButtonVariant.light,
              size: AppButtonSize.small,
              onPressed: onCancelEdit,
            ),
            const SizedBox(width: AppSpacing.md),
            AppButton(
              label: 'Done',
              size: AppButtonSize.small,
              busy: busy,
              onPressed: onSaveEdit,
            ),
          ],
        ),
      );
    }

    final TextEditingController? comment = commentController;
    final VoidCallback? send = onSendComment;
    if (mode == ReviewCardMode.commenting && comment != null && send != null) {
      column.add(const SizedBox(height: AppSpacing.md));
      column.add(
        CommentComposer(
          controller: comment,
          onSend: send,
          busy: busy,
          errorText: errorText,
        ),
      );
    }

    Color outline = AppColors.borderInput;
    if (mode == ReviewCardMode.editing) {
      outline = AppColors.primary;
    }
    return Padding(
      padding: const EdgeInsets.only(bottom: AppSpacing.md),
      child: SectionCard(
        outline: outline,
        shadow: false,
        padding: const EdgeInsets.all(AppSpacing.md),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: column,
        ),
      ),
    );
  }

  Widget _icon(
    IconData icon,
    String tooltip,
    Color color,
    VoidCallback? onPressed,
  ) {
    return IconButton(
      tooltip: tooltip,
      onPressed: onPressed,
      icon: Icon(icon, size: AppSizes.icon, color: color),
    );
  }
}

// The fixed buttons under the review list.
//
// Used in: Director, Acting Director and HOD paper review.
class ReviewActionBar extends StatelessWidget {
  const ReviewActionBar({
    super.key,
    required this.onRequestChanges,
    required this.onApprove,
    this.note = 'Changes apply to this paper only',
  });

  // Null shows the button disabled, for example before every question has
  // been viewed.
  final VoidCallback? onRequestChanges;
  final VoidCallback? onApprove;
  final String note;

  @override
  Widget build(BuildContext context) {
    return Column(
      mainAxisSize: MainAxisSize.min,
      children: [
        Row(
          children: [
            Expanded(
              child: AppButton(
                label: 'Request Changes',
                variant: AppButtonVariant.danger,
                expand: true,
                onPressed: onRequestChanges,
              ),
            ),
            const SizedBox(width: AppSpacing.md),
            Expanded(
              child: AppButton(
                label: 'Approved',
                expand: true,
                onPressed: onApprove,
              ),
            ),
          ],
        ),
        const SizedBox(height: AppSpacing.xs),
        Text(note, textAlign: TextAlign.center, style: AppTextStyles.caption),
      ],
    );
  }
}
