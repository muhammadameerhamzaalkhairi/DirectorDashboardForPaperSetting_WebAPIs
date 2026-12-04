import 'package:material_ui/material_ui.dart';

import '../../theme/app_colors.dart';
import '../../theme/app_dimensions.dart';
import '../../theme/app_typography.dart';
import '../../theme/dashed_border.dart';
import '../shared/app_button.dart';
import '../shared/app_dropdown.dart';
import '../shared/app_text_field.dart';
import '../shared/clo_multi_select.dart';
import '../shared/editor_toolbar.dart';
import '../shared/grip_handle.dart';
import '../shared/section_card.dart';
import 'difficulty_selector.dart';

// Topic, CLOs, difficulty, marks and text of a question or of one part, laid
// out as on "Create Question". With totalLabel the marks come from the parts.
// A part that has sub-parts is not scored itself (showScoring: false).
//
// Used in: question editor.
class QuestionFields extends StatelessWidget {
  const QuestionFields({
    super.key,
    required this.textController,
    required this.onTool,
    this.showScoring = true,
    this.topics = const [],
    this.topicId,
    this.onTopicChanged,
    this.clos = const [],
    this.selectedCloIds = const {},
    this.onClosChanged,
    this.difficulty,
    this.onDifficultyChanged,
    this.marksController,
    this.totalLabel,
    this.marksFromParts = false,
    this.onTextChanged,
    this.onMarksChanged,
    this.enabledTools = const {EditorTool.paste},
    this.images,
  });

  final TextEditingController textController;
  final ValueChanged<EditorTool> onTool;
  final bool showScoring;
  final List<DropdownOption<int>> topics;
  final int? topicId;
  final ValueChanged<int?>? onTopicChanged;
  final List<CloOption> clos;
  final Set<int> selectedCloIds;
  final ValueChanged<Set<int>>? onClosChanged;
  final String? difficulty;
  final ValueChanged<String>? onDifficultyChanged;
  final TextEditingController? marksController;
  // Shows the read-only "Total Marks" box when given.
  final String? totalLabel;
  // Greys out "Set Marks" because the parts carry the marks.
  final bool marksFromParts;
  final ValueChanged<String>? onTextChanged;
  final ValueChanged<String>? onMarksChanged;
  final Set<EditorTool> enabledTools;
  // Attached images, shown under the text.
  final Widget? images;

  Future<void> _pickClos(BuildContext context) async {
    final Set<int>? chosen = await showCloPicker(
      context,
      options: clos,
      selected: selectedCloIds,
    );
    if (chosen != null) {
      onClosChanged?.call(chosen);
    }
  }

  // Codes of the chosen CLOs, for example "CLO-1, CLO-3".
  String _cloLabel() {
    final List<String> codes = [];
    for (final CloOption clo in clos) {
      if (selectedCloIds.contains(clo.id)) {
        codes.add(clo.code);
      }
    }
    if (codes.isEmpty) {
      return '-- CLO --';
    }
    return codes.join(', ');
  }

  @override
  Widget build(BuildContext context) {
    final List<Widget> column = [];
    if (showScoring) {
      column.add(
        Row(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Expanded(
              child: AppDropdown<int>(
                label: 'Topic',
                options: topics,
                value: topicId,
                onChanged: onTopicChanged,
              ),
            ),
            const SizedBox(width: AppSpacing.md),
            Expanded(
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  const Text('CLO', style: AppTextStyles.label),
                  const SizedBox(height: AppSpacing.xxs),
                  AppButton(
                    label: _cloLabel(),
                    trailingIcon: Icons.keyboard_arrow_down,
                    variant: AppButtonVariant.light,
                    size: AppButtonSize.medium,
                    expand: true,
                    tight: true,
                    onPressed: () {
                      _pickClos(context);
                    },
                  ),
                ],
              ),
            ),
          ],
        ),
      );
      column.add(const SizedBox(height: AppSpacing.md));
      column.add(_scoreRow());
      column.add(const SizedBox(height: AppSpacing.md));
    }
    column.add(
      AppTextField(
        label: 'QUESTION',
        hint: 'Write the question here',
        controller: textController,
        lines: 4,
        onChanged: onTextChanged,
      ),
    );
    column.add(const SizedBox(height: AppSpacing.xs));
    final Widget? attached = images;
    if (attached != null) {
      column.add(attached);
    }
    column.add(EditorToolbar(onTool: onTool, enabledTools: enabledTools));
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      mainAxisSize: MainAxisSize.min,
      children: column,
    );
  }

  Widget _scoreRow() {
    final List<Widget> row = [
      Expanded(
        flex: 5,
        child: DifficultySelector(
          value: difficulty,
          onChanged: onDifficultyChanged,
        ),
      ),
    ];
    final String? total = totalLabel;
    if (total != null) {
      row.add(const SizedBox(width: AppSpacing.xs));
      row.add(
        Expanded(
          flex: 3,
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              const Text('Total Marks', style: AppTextStyles.label),
              const SizedBox(height: AppSpacing.xxs),
              Container(
                height: AppSizes.fieldCompact,
                width: double.infinity,
                alignment: Alignment.centerLeft,
                padding: const EdgeInsets.symmetric(horizontal: AppSpacing.md),
                decoration: BoxDecoration(
                  color: AppColors.background,
                  borderRadius: BorderRadius.circular(AppRadius.input),
                  border: Border.all(color: AppColors.borderInput),
                ),
                child: Text(
                  total,
                  style: AppTextStyles.body.copyWith(
                    color: AppColors.textSecondary,
                  ),
                ),
              ),
            ],
          ),
        ),
      );
    }
    row.add(const SizedBox(width: AppSpacing.xs));
    row.add(
      Expanded(
        flex: 3,
        child: AppTextField(
          label: 'Set Marks',
          controller: marksController,
          keyboardType: TextInputType.number,
          enabled: !marksFromParts,
          onChanged: onMarksChanged,
        ),
      ),
    );
    return Row(crossAxisAlignment: CrossAxisAlignment.start, children: row);
  }
}

// The dashed "+ Add Part" / "Add Sub Part" button.
//
// Used in: question editor.
class DashedAddButton extends StatelessWidget {
  const DashedAddButton({
    super.key,
    required this.label,
    required this.onPressed,
  });

  final String label;
  final VoidCallback? onPressed;

  @override
  Widget build(BuildContext context) {
    Color color = AppColors.primary;
    if (onPressed == null) {
      color = AppColors.textInactive;
    }
    return InkWell(
      onTap: onPressed,
      borderRadius: BorderRadius.circular(AppRadius.lg),
      child: Container(
        width: double.infinity,
        height: AppSizes.button,
        decoration: ShapeDecoration(shape: DashedBorder(color: color)),
        child: Row(
          mainAxisAlignment: MainAxisAlignment.center,
          children: [
            Icon(Icons.add, size: AppSizes.iconSmall, color: color),
            const SizedBox(width: AppSpacing.xxs),
            Text(label, style: AppTextStyles.button.copyWith(color: color)),
          ],
        ),
      ),
    );
  }
}

// One part of a question, such as "Part (a)", with its sub-parts below.
//
// Used in: question editor.
class QuestionPartEditor extends StatelessWidget {
  const QuestionPartEditor({
    super.key,
    required this.label,
    required this.fields,
    required this.onDelete,
    this.onMoveUp,
    this.onMoveDown,
    this.subParts = const [],
    this.onAddSubPart,
  });

  final String label;
  final QuestionFields fields;
  // Null disables the bin.
  final VoidCallback? onDelete;
  final VoidCallback? onMoveUp;
  final VoidCallback? onMoveDown;
  final List<Widget> subParts;
  // Null hides "Add Sub Part".
  final VoidCallback? onAddSubPart;

  @override
  Widget build(BuildContext context) {
    final List<Widget> column = [
      Row(
        children: [
          GripHandle(onMoveEarlier: onMoveUp, onMoveLater: onMoveDown),
          Expanded(child: Text(label, style: AppTextStyles.cardTitle)),
          IconButton(
            tooltip: 'Delete part',
            onPressed: onDelete,
            icon: const Icon(Icons.delete_outline, size: AppSizes.icon),
            color: AppColors.danger,
            disabledColor: AppColors.textInactive,
          ),
        ],
      ),
      fields,
    ];
    for (final Widget part in subParts) {
      column.add(const SizedBox(height: AppSpacing.md));
      column.add(part);
    }
    if (onAddSubPart != null) {
      column.add(const SizedBox(height: AppSpacing.md));
      column.add(
        DashedAddButton(label: 'Add Sub Part', onPressed: onAddSubPart),
      );
    }
    return SectionCard(
      outline: AppColors.borderInput,
      shadow: false,
      padding: const EdgeInsets.all(AppSpacing.md),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: column,
      ),
    );
  }
}
