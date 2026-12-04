import 'package:material_ui/material_ui.dart';

import '../../theme/app_colors.dart';
import '../../theme/app_dimensions.dart';
import '../../theme/app_typography.dart';
import 'app_button.dart';
import 'state_views.dart';

// One course learning outcome that can be ticked.
class CloOption {
  const CloOption(this.id, this.code, this.statement);

  final int id;
  final String code;
  final String statement;
}

// Opens the CLO list in a dialog. Returns the new selection after "Done", or
// null when the user closes the dialog.
Future<Set<int>?> showCloPicker(
  BuildContext context, {
  required List<CloOption> options,
  required Set<int> selected,
}) {
  return showDialog<Set<int>>(
    context: context,
    builder: (BuildContext dialogContext) {
      return CloPickerDialog(options: options, selected: selected);
    },
  );
}

class CloPickerDialog extends StatefulWidget {
  const CloPickerDialog({
    super.key,
    required this.options,
    required this.selected,
  });

  final List<CloOption> options;
  final Set<int> selected;

  @override
  State<CloPickerDialog> createState() {
    return _CloPickerDialogState();
  }
}

class _CloPickerDialogState extends State<CloPickerDialog> {
  // A copy, so closing the dialog keeps the old selection.
  late final Set<int> _selected = Set<int>.of(widget.selected);

  @override
  Widget build(BuildContext context) {
    return Dialog(
      insetPadding: const EdgeInsets.all(AppSpacing.xxl),
      child: SingleChildScrollView(
        padding: const EdgeInsets.all(AppSpacing.lg),
        child: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            CloMultiSelect(
              options: widget.options,
              selected: _selected,
              onToggle: (int id) {
                setState(() {
                  if (_selected.contains(id)) {
                    _selected.remove(id);
                  } else {
                    _selected.add(id);
                  }
                });
              },
            ),
            const SizedBox(height: AppSpacing.md),
            AppButton(
              label: 'Done',
              expand: true,
              size: AppButtonSize.medium,
              onPressed: () {
                Navigator.pop(context, _selected);
              },
            ),
          ],
        ),
      ),
    );
  }
}

// Checkboxes for CLOs. The arrow opens the full CLO statement.
//
// Used in: question editor (teacher), setter assignment (HOD) and the CLO
// proposal.
class CloMultiSelect extends StatefulWidget {
  const CloMultiSelect({
    super.key,
    required this.options,
    required this.selected,
    required this.onToggle,
  });

  final List<CloOption> options;
  final Set<int> selected;
  final ValueChanged<int> onToggle;

  @override
  State<CloMultiSelect> createState() {
    return _CloMultiSelectState();
  }
}

class _CloMultiSelectState extends State<CloMultiSelect> {
  // CLOs whose statement is open.
  final Set<int> _open = <int>{};

  @override
  Widget build(BuildContext context) {
    if (widget.options.isEmpty) {
      return const EmptyState(
        title: 'No CLOs yet',
        message: 'Add course learning outcomes first.',
        icon: Icons.checklist,
      );
    }
    final List<Widget> rows = [];
    for (final CloOption option in widget.options) {
      rows.add(_row(option));
    }
    return Column(mainAxisSize: MainAxisSize.min, children: rows);
  }

  Widget _row(CloOption option) {
    final bool open = _open.contains(option.id);
    IconData arrow = Icons.keyboard_arrow_down;
    String tooltip = 'Show statement';
    if (open) {
      arrow = Icons.keyboard_arrow_up;
      tooltip = 'Hide statement';
    }

    final List<Widget> column = [
      Container(
        decoration: BoxDecoration(
          borderRadius: BorderRadius.circular(AppRadius.input),
          border: Border.all(color: AppColors.borderControl),
        ),
        child: Row(
          children: [
            Checkbox(
              value: widget.selected.contains(option.id),
              onChanged: (bool? value) {
                widget.onToggle(option.id);
              },
            ),
            Expanded(child: Text(option.code, style: AppTextStyles.button)),
            IconButton(
              tooltip: tooltip,
              icon: Icon(arrow, size: AppSizes.icon),
              onPressed: () {
                setState(() {
                  if (open) {
                    _open.remove(option.id);
                  } else {
                    _open.add(option.id);
                  }
                });
              },
            ),
          ],
        ),
      ),
    ];
    if (open) {
      column.add(
        Padding(
          padding: const EdgeInsets.fromLTRB(
            AppSizes.avatar + AppSpacing.xs,
            AppSpacing.xs,
            AppSpacing.md,
            0,
          ),
          child: Align(
            alignment: Alignment.centerLeft,
            child: Text(option.statement, style: AppTextStyles.bodySmall),
          ),
        ),
      );
    }
    return Padding(
      padding: const EdgeInsets.only(bottom: AppSpacing.xs),
      child: Column(children: column),
    );
  }
}
