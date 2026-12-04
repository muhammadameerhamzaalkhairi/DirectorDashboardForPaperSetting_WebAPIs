import 'package:material_ui/material_ui.dart';

import '../../theme/app_colors.dart';
import '../../theme/app_dimensions.dart';
import '../../theme/app_typography.dart';
import '../shared/app_button.dart';
import '../shared/app_text_field.dart';
import '../shared/section_card.dart';

// "Set Total Marks" with the editing tools. A null callback disables a tool;
// undo and redo have no API yet (gap 2).
//
// Used in: teacher paper workspace.
class TotalMarksBar extends StatelessWidget {
  const TotalMarksBar({
    super.key,
    required this.controller,
    required this.onSet,
    this.onUndo,
    this.onRedo,
    this.onPaste,
    this.onCopy,
    this.busy = false,
    this.errorText,
    this.note,
  });

  final TextEditingController controller;
  final VoidCallback? onSet;
  final VoidCallback? onUndo;
  final VoidCallback? onRedo;
  final VoidCallback? onPaste;
  final VoidCallback? onCopy;
  final bool busy;
  final String? errorText;
  // A quiet explanation under the row.
  final String? note;

  @override
  Widget build(BuildContext context) {
    return SectionCard(
      padding: const EdgeInsets.all(AppSpacing.md),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          const Text('Set Total Marks', style: AppTextStyles.label),
          const SizedBox(height: AppSpacing.xs),
          Row(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              SizedBox(
                width: AppSizes.marksField,
                child: AppTextField(
                  controller: controller,
                  hint: 'Marks',
                  keyboardType: TextInputType.number,
                  enabled: onSet != null && !busy,
                ),
              ),
              const SizedBox(width: AppSpacing.xs),
              AppButton(
                label: 'Set',
                size: AppButtonSize.medium,
                busy: busy,
                onPressed: onSet,
              ),
              const Spacer(),
              _tool(Icons.undo, 'Undo', onUndo),
              _tool(Icons.redo, 'Redo', onRedo),
              _tool(Icons.content_paste, 'Paste copied questions', onPaste),
              _tool(Icons.copy, 'Copy from past papers', onCopy),
            ],
          ),
          _errorLine(),
          _noteLine(),
        ],
      ),
    );
  }

  Widget _noteLine() {
    final String? text = note;
    if (text == null) {
      return const SizedBox();
    }
    return Padding(
      padding: const EdgeInsets.only(top: AppSpacing.xxs),
      child: Text(text, style: AppTextStyles.caption),
    );
  }

  Widget _errorLine() {
    final String? problem = errorText;
    if (problem == null) {
      return const SizedBox();
    }
    return Padding(
      padding: const EdgeInsets.only(top: AppSpacing.xxs),
      child: Text(
        problem,
        style: AppTextStyles.caption.copyWith(color: AppColors.errorText),
      ),
    );
  }

  Widget _tool(IconData icon, String tooltip, VoidCallback? onPressed) {
    return SizedBox(
      width: AppSizes.buttonSmall,
      height: AppSizes.button,
      child: IconButton(
        tooltip: tooltip,
        onPressed: onPressed,
        padding: EdgeInsets.zero,
        color: AppColors.primary,
        disabledColor: AppColors.textInactive,
        icon: Icon(icon, size: AppSizes.icon),
      ),
    );
  }
}
