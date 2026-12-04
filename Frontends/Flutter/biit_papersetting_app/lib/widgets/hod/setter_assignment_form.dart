import 'package:material_ui/material_ui.dart';

import '../../theme/app_colors.dart';
import '../../theme/app_dimensions.dart';
import '../../theme/app_typography.dart';
import '../shared/app_banner.dart';
import '../shared/app_button.dart';
import '../shared/app_dropdown.dart';
import '../shared/clo_multi_select.dart';

// The current choices for one exam (Mid or Final) of a course.
class ExamAssignment {
  const ExamAssignment({
    required this.examLabel,
    required this.teachers,
    required this.teacherId,
    required this.clos,
    required this.cloIds,
    this.teacherLocked = false,
    this.closLocked = false,
    this.onPlan,
  });

  // "Mid Term" or "Final Term".
  final String examLabel;
  final List<DropdownOption<int>> teachers;
  final int? teacherId;
  final List<CloOption> clos;
  final Set<int> cloIds;
  // The setter is fixed once the paper has been submitted.
  final bool teacherLocked;
  // The CLOs are fixed once drafting has started.
  final bool closLocked;
  // Set when this exam is not planned yet: shows "Plan exam" instead.
  final VoidCallback? onPlan;
}

// Teacher and CLO pickers for each exam, with "Save Assignment". The screen
// keeps the choices and rebuilds this form when they change.
//
// Used in: HOD "Assign Paper" (inside the expanded course card).
class SetterAssignmentForm extends StatelessWidget {
  const SetterAssignmentForm({
    super.key,
    required this.exams,
    required this.onTeacherChanged,
    required this.onClosChanged,
    required this.onSave,
    this.busy = false,
    this.errorMessage,
  });

  final List<ExamAssignment> exams;
  // The first value is the index of the exam in the list.
  final void Function(int examIndex, int? teacherId) onTeacherChanged;
  final void Function(int examIndex, Set<int> cloIds) onClosChanged;
  // Null while there is nothing valid to save.
  final VoidCallback? onSave;
  final bool busy;
  final String? errorMessage;

  Future<void> _pickClos(BuildContext context, int index) async {
    final ExamAssignment exam = exams[index];
    final Set<int>? chosen = await showCloPicker(
      context,
      options: exam.clos,
      selected: exam.cloIds,
    );
    if (chosen != null) {
      onClosChanged(index, chosen);
    }
  }

  @override
  Widget build(BuildContext context) {
    final List<Widget> column = [];
    for (int index = 0; index < exams.length; index++) {
      column.add(_examBlock(context, index));
    }
    final String? problem = errorMessage;
    if (problem != null) {
      column.add(AppBanner(message: problem, tone: BannerTone.error));
      column.add(const SizedBox(height: AppSpacing.xs));
    }
    column.add(
      AppButton(
        label: 'Save Assignment',
        size: AppButtonSize.medium,
        expand: true,
        busy: busy,
        onPressed: onSave,
      ),
    );
    return Column(
      mainAxisSize: MainAxisSize.min,
      crossAxisAlignment: CrossAxisAlignment.start,
      children: column,
    );
  }

  Widget _examBlock(BuildContext context, int index) {
    final ExamAssignment exam = exams[index];
    final VoidCallback? plan = exam.onPlan;
    if (plan != null) {
      return _unplannedBlock(exam, plan);
    }

    ValueChanged<int?>? changeTeacher = (int? value) {
      onTeacherChanged(index, value);
    };
    VoidCallback? chooseClos = () {
      _pickClos(context, index);
    };
    if (exam.teacherLocked) {
      changeTeacher = null;
    }
    if (exam.closLocked) {
      chooseClos = null;
    }
    String cloLabel = '-- Select CLO --';
    if (exam.cloIds.isNotEmpty) {
      cloLabel = '${exam.cloIds.length} CLOs selected';
    }

    final List<Widget> column = [
      Text(exam.examLabel, style: AppTextStyles.label),
      const SizedBox(height: AppSpacing.xs),
      Row(
        children: [
          Expanded(
            child: AppDropdown<int>(
              options: exam.teachers,
              value: exam.teacherId,
              hint: '-- Select Teacher --',
              onChanged: changeTeacher,
            ),
          ),
          const SizedBox(width: AppSpacing.xs),
          Expanded(
            child: AppButton(
              label: cloLabel,
              trailingIcon: Icons.keyboard_arrow_down,
              variant: AppButtonVariant.light,
              size: AppButtonSize.medium,
              expand: true,
              onPressed: chooseClos,
            ),
          ),
        ],
      ),
    ];
    String? lockNote;
    if (exam.closLocked) {
      lockNote = 'CLOs are locked: drafting has started.';
    }
    if (exam.teacherLocked) {
      lockNote = 'Locked: the paper has already been submitted.';
    }
    if (lockNote != null) {
      column.add(const SizedBox(height: AppSpacing.xxs));
      column.add(
        Text(
          lockNote,
          style: AppTextStyles.caption.copyWith(color: AppColors.cautionText),
        ),
      );
    }
    return Padding(
      padding: const EdgeInsets.only(bottom: AppSpacing.md),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: column,
      ),
    );
  }

  Widget _unplannedBlock(ExamAssignment exam, VoidCallback plan) {
    return Padding(
      padding: const EdgeInsets.only(bottom: AppSpacing.md),
      child: Row(
        children: [
          Expanded(
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Text(exam.examLabel, style: AppTextStyles.label),
                const Text('Not planned yet', style: AppTextStyles.caption),
              ],
            ),
          ),
          AppButton(
            label: 'Plan exam',
            variant: AppButtonVariant.light,
            size: AppButtonSize.small,
            onPressed: plan,
          ),
        ],
      ),
    );
  }
}
