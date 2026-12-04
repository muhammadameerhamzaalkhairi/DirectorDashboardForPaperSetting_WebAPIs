import 'package:material_ui/material_ui.dart';

import '../../theme/app_colors.dart';
import '../../theme/app_dimensions.dart';
import '../../theme/app_typography.dart';
import '../shared/app_button.dart';
import '../shared/app_dropdown.dart';
import '../shared/question_content.dart';
import '../shared/section_card.dart';

// A written question in the workspace.
//
// Used in: teacher paper workspace and the extra questions list.
class QuestionCard extends StatelessWidget {
  const QuestionCard({
    super.key,
    required this.numberLabel,
    required this.content,
    required this.author,
    this.directorCommented = false,
    this.onComments,
    this.onCopy,
    this.onEdit,
    this.onDelete,
    this.onMoveToPaper,
    this.media,
  });

  final String numberLabel;
  final QuestionContent content;
  final String author;
  // Shows the "Director commented" link.
  final bool directorCommented;
  final VoidCallback? onComments;
  // Null hides the matching icon.
  final VoidCallback? onCopy;
  final VoidCallback? onEdit;
  final VoidCallback? onDelete;
  // Only for extra questions.
  final VoidCallback? onMoveToPaper;
  // Attached images, shown under the question.
  final Widget? media;

  @override
  Widget build(BuildContext context) {
    final List<Widget> title = [
      Expanded(child: Text(numberLabel, style: AppTextStyles.sectionTitle)),
    ];
    if (onCopy != null) {
      title.add(_icon(Icons.copy, 'Copy', AppColors.primary, onCopy));
    }
    if (onEdit != null) {
      title.add(
        _icon(Icons.edit_outlined, 'Edit', AppColors.textPrimary, onEdit),
      );
    }
    if (onDelete != null) {
      title.add(
        _icon(Icons.delete_outline, 'Remove', AppColors.danger, onDelete),
      );
    }

    final List<Widget> column = [
      Row(children: title),
      content,
      const SizedBox(height: AppSpacing.xs),
    ];
    final Widget? attached = media;
    if (attached != null) {
      column.add(attached);
    }
    if (directorCommented) {
      column.add(
        TextLinkButton(
          label: 'Director commented',
          icon: Icons.chat_bubble_outline,
          color: AppColors.warningText,
          onPressed: onComments,
        ),
      );
    }
    column.add(Text('By: $author', style: AppTextStyles.caption));
    if (onMoveToPaper != null) {
      column.add(const SizedBox(height: AppSpacing.md));
      column.add(
        AppButton(
          label: 'Move to Paper',
          size: AppButtonSize.medium,
          expand: true,
          onPressed: onMoveToPaper,
        ),
      );
    }
    return SectionCard(
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: column,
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

// An empty question slot: write it yourself or assign it to a collaborator.
//
// Used in: teacher paper workspace.
class NewQuestionCard extends StatelessWidget {
  const NewQuestionCard({
    super.key,
    required this.numberLabel,
    required this.teachers,
    required this.selectedTeacherId,
    required this.onCreate,
    required this.onTeacherChanged,
    required this.onAssign,
    this.onDiscard,
    this.assignNote,
  });

  final String numberLabel;
  final List<DropdownOption<int>> teachers;
  final int? selectedTeacherId;
  final VoidCallback onCreate;
  final ValueChanged<int?>? onTeacherChanged;
  final VoidCallback? onAssign;
  // The bin that removes the empty slot.
  final VoidCallback? onDiscard;
  // Why assigning is not possible.
  final String? assignNote;

  @override
  Widget build(BuildContext context) {
    final List<Widget> title = [
      Expanded(child: Text(numberLabel, style: AppTextStyles.sectionTitle)),
    ];
    if (onDiscard != null) {
      title.add(
        IconButton(
          tooltip: 'Remove',
          onPressed: onDiscard,
          icon: const Icon(
            Icons.delete_outline,
            size: AppSizes.icon,
            color: AppColors.danger,
          ),
        ),
      );
    }
    final List<Widget> column = [
      Row(children: title),
      const SizedBox(height: AppSpacing.xs),
      const Text(
        'How would you like to create this question?',
        style: AppTextStyles.button,
      ),
      const SizedBox(height: AppSpacing.md),
      AppButton(
        label: 'Create myself',
        expand: true,
        size: AppButtonSize.medium,
        onPressed: onCreate,
      ),
      const Padding(
        padding: EdgeInsets.symmetric(vertical: AppSpacing.md),
        child: Row(
          children: [
            Expanded(child: Divider()),
            Padding(
              padding: EdgeInsets.symmetric(horizontal: AppSpacing.md),
              child: Text('OR', style: AppTextStyles.caption),
            ),
            Expanded(child: Divider()),
          ],
        ),
      ),
      Row(
        children: [
          Expanded(
            child: AppDropdown<int>(
              options: teachers,
              value: selectedTeacherId,
              hint: '-- Select Teacher --',
              onChanged: onTeacherChanged,
            ),
          ),
          const SizedBox(width: AppSpacing.xs),
          AppButton(
            label: 'Assign',
            size: AppButtonSize.medium,
            onPressed: onAssign,
          ),
        ],
      ),
    ];
    final String? note = assignNote;
    if (note != null) {
      column.add(const SizedBox(height: AppSpacing.xs));
      column.add(Text(note, style: AppTextStyles.caption));
    }
    return SectionCard(
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: column,
      ),
    );
  }
}

// A question that another teacher has been asked to write.
//
// Used in: teacher paper workspace.
class AssignedQuestionCard extends StatelessWidget {
  const AssignedQuestionCard({
    super.key,
    required this.numberLabel,
    required this.teacherName,
    this.teachers = const [],
    this.selectedTeacherId,
    this.onTeacherChanged,
    this.onChange,
    this.onDiscard,
    this.onWrite,
    this.note,
  });

  final String numberLabel;
  final String teacherName;
  final List<DropdownOption<int>> teachers;
  final int? selectedTeacherId;
  // Null hides the teacher list and "Change" (not the setter).
  final ValueChanged<int?>? onTeacherChanged;
  final VoidCallback? onChange;
  // The bin that removes the assignment.
  final VoidCallback? onDiscard;
  // Shown to the assigned teacher.
  final VoidCallback? onWrite;
  final String? note;

  @override
  Widget build(BuildContext context) {
    final List<Widget> title = [
      Expanded(child: Text(numberLabel, style: AppTextStyles.sectionTitle)),
    ];
    if (onDiscard != null) {
      title.add(
        IconButton(
          tooltip: 'Remove',
          onPressed: onDiscard,
          icon: const Icon(
            Icons.delete_outline,
            size: AppSizes.icon,
            color: AppColors.danger,
          ),
        ),
      );
    }
    final List<Widget> column = [
      Row(children: title),
      const SizedBox(height: AppSpacing.xs),
      Text.rich(
        TextSpan(
          text: 'Assigned To: ',
          style: AppTextStyles.body,
          children: [TextSpan(text: teacherName, style: AppTextStyles.button)],
        ),
      ),
    ];
    if (onTeacherChanged != null) {
      column.add(const SizedBox(height: AppSpacing.md));
      column.add(
        Row(
          children: [
            Expanded(
              child: AppDropdown<int>(
                options: teachers,
                value: selectedTeacherId,
                hint: '-- Select Teacher --',
                onChanged: onTeacherChanged,
              ),
            ),
            const SizedBox(width: AppSpacing.xs),
            AppButton(
              label: 'Change',
              size: AppButtonSize.medium,
              onPressed: onChange,
            ),
          ],
        ),
      );
    }
    if (onWrite != null) {
      column.add(const SizedBox(height: AppSpacing.md));
      column.add(
        AppButton(
          label: 'Write question',
          size: AppButtonSize.medium,
          expand: true,
          onPressed: onWrite,
        ),
      );
    }
    final String? extra = note;
    if (extra != null) {
      column.add(const SizedBox(height: AppSpacing.xs));
      column.add(Text(extra, style: AppTextStyles.caption));
    }
    return SectionCard(
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: column,
      ),
    );
  }
}
