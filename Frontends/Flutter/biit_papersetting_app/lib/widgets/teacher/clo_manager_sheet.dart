import 'package:material_ui/material_ui.dart';

import '../../theme/app_colors.dart';
import '../../theme/app_dimensions.dart';
import '../../theme/app_typography.dart';
import '../shared/app_banner.dart';
import '../shared/app_button.dart';
import '../shared/app_text_field.dart';
import '../shared/bottom_sheet_frame.dart';
import '../shared/clo_multi_select.dart';
import '../shared/section_card.dart';
import '../shared/state_views.dart';

// Saves the whole CLO list and the ticked proposal. A new CLO has a negative
// id. It returns null when it worked, or a message.
typedef CloSaveAction = Future<String?> Function(
  List<CloOption> clos,
  Set<int> proposed,
);

// Lists the CLOs of a course, adds and edits them, then saves them together.
// There is no delete endpoint (gap 3), so allowDelete is false by default and
// only removes CLOs that were added in this sheet and not yet saved.
//
// Used in: teacher "CLO" on a course card.
class CloManagerSheet extends StatefulWidget {
  const CloManagerSheet({
    super.key,
    required this.clos,
    required this.onSave,
    this.allowDelete = false,
    this.courseTitle,
    this.proposed,
    this.proposalLocked = false,
    this.confirmed = const {},
  });

  final List<CloOption> clos;
  final CloSaveAction onSave;
  final bool allowDelete;
  final String? courseTitle;
  // The CLOs already proposed for the exam. Null hides the tick boxes.
  final Set<int>? proposed;
  // True once the exam's CLOs can no longer change.
  final bool proposalLocked;
  // CLOs the HOD confirmed for this exam: their wording is frozen.
  final Set<int> confirmed;

  @override
  State<CloManagerSheet> createState() {
    return _CloManagerSheetState();
  }
}

class _CloManagerSheetState extends State<CloManagerSheet> {
  late final List<CloOption> _clos = List<CloOption>.of(widget.clos);
  final TextEditingController _code = TextEditingController();
  final TextEditingController _statement = TextEditingController();
  late final Set<int> _proposed = Set<int>.of(widget.proposed ?? <int>{});
  // Id of the CLO being edited, or null.
  int? _editingId;
  int _nextNewId = -1;
  String _search = '';
  bool _busy = false;
  String? _error;

  @override
  void dispose() {
    _code.dispose();
    _statement.dispose();
    super.dispose();
  }

  void _startEdit(CloOption clo) {
    setState(() {
      _editingId = clo.id;
      _code.text = clo.code;
      _statement.text = clo.statement;
      _error = null;
    });
  }

  void _add() {
    final CloOption clo = CloOption(_nextNewId, 'CLO-${_clos.length + 1}', '');
    _nextNewId = _nextNewId - 1;
    _clos.add(clo);
    _startEdit(clo);
  }

  void _finishEdit() {
    final String code = _code.text.trim();
    final String statement = _statement.text.trim();
    if (code.isEmpty || statement.isEmpty) {
      setState(() {
        _error = 'Enter both the code and the statement.';
      });
      return;
    }
    setState(() {
      for (int index = 0; index < _clos.length; index++) {
        if (_clos[index].id == _editingId) {
          _clos[index] = CloOption(_clos[index].id, code, statement);
        }
      }
      _editingId = null;
      _error = null;
    });
  }

  void _cancelEdit() {
    setState(() {
      // A new CLO that was never filled in is removed again.
      for (int index = _clos.length - 1; index >= 0; index--) {
        if (_clos[index].id == _editingId && _clos[index].statement.isEmpty) {
          _proposed.remove(_clos[index].id);
          _clos.removeAt(index);
        }
      }
      _editingId = null;
      _error = null;
    });
  }

  void _delete(CloOption clo) {
    setState(() {
      _clos.remove(clo);
      _proposed.remove(clo.id);
    });
  }

  Future<void> _save() async {
    setState(() {
      _busy = true;
      _error = null;
    });
    final String? problem = await widget.onSave(_clos, _proposed);
    if (!mounted) {
      return;
    }
    if (problem == null) {
      Navigator.pop(context, true);
    } else {
      setState(() {
        _busy = false;
        _error = problem;
      });
    }
  }

  @override
  Widget build(BuildContext context) {
    final List<Widget> children = [
      AppSearchField(
        hint: 'Search CLOs',
        onChanged: (String value) {
          setState(() {
            _search = value.trim().toLowerCase();
          });
        },
      ),
      const SizedBox(height: AppSpacing.md),
    ];
    if (widget.proposed != null) {
      String help = 'Tick the CLOs you propose for this exam. The HOD decides.';
      if (widget.proposalLocked) {
        help = 'The CLOs of this exam are locked: drafting has started.';
      }
      children.add(Text(help, style: AppTextStyles.bodySmall));
      children.add(const SizedBox(height: AppSpacing.md));
    }

    int shown = 0;
    for (final CloOption clo in _clos) {
      final String words = '${clo.code} ${clo.statement}'.toLowerCase();
      if (clo.id == _editingId) {
        children.add(_editor());
        shown = shown + 1;
      } else if (_search.isEmpty || words.contains(_search)) {
        children.add(_card(clo));
        shown = shown + 1;
      }
    }
    if (shown == 0) {
      children.add(
        const EmptyState(
          title: 'No CLOs',
          message: 'Add a course learning outcome.',
          icon: Icons.checklist,
        ),
      );
    }

    final String? problem = _error;
    if (problem != null) {
      children.add(AppBanner(message: problem, tone: BannerTone.error));
      children.add(const SizedBox(height: AppSpacing.md));
    }

    VoidCallback? add = _add;
    VoidCallback? save = _save;
    // Finish the open CLO before adding another one or saving.
    if (_editingId != null) {
      add = null;
      save = null;
    }
    children.add(
      AppButton(
        label: 'Add CLO',
        icon: Icons.add,
        variant: AppButtonVariant.outline,
        expand: true,
        onPressed: add,
      ),
    );

    return BottomSheetFrame(
      title: 'Manage CLOs',
      subtitle: widget.courseTitle,
      footer: AppButton(
        label: 'Save CLO changes',
        expand: true,
        busy: _busy,
        onPressed: save,
      ),
      children: children,
    );
  }

  Widget _card(CloOption clo) {
    final List<Widget> row = [
      Expanded(
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Text(
              clo.code,
              style: AppTextStyles.label.copyWith(color: AppColors.primary),
            ),
            Text(clo.statement, style: AppTextStyles.body),
          ],
        ),
      ),
    ];
    if (!widget.confirmed.contains(clo.id)) {
      row.add(
        IconButton(
          tooltip: 'Edit CLO',
          onPressed: () {
            _startEdit(clo);
          },
          icon: const Icon(Icons.edit_outlined, size: AppSizes.icon),
        ),
      );
    }
    if (widget.allowDelete || clo.id < 0) {
      row.add(
        IconButton(
          tooltip: 'Delete CLO',
          onPressed: () {
            _delete(clo);
          },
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
      child: SectionCard(
        outline: AppColors.borderInput,
        shadow: false,
        padding: const EdgeInsets.all(AppSpacing.md),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: _cardLines(clo, row),
        ),
      ),
    );
  }

  // The CLO text row, then the notes and the proposal tick box below it.
  List<Widget> _cardLines(CloOption clo, List<Widget> row) {
    final List<Widget> lines = [Row(children: row)];
    if (widget.confirmed.contains(clo.id)) {
      lines.add(
        const Text(
          'Confirmed by the HOD: the wording is frozen.',
          style: AppTextStyles.caption,
        ),
      );
    }
    if (widget.proposed != null) {
      ValueChanged<bool?>? tick = (bool? value) {
        setState(() {
          if (value == true) {
            _proposed.add(clo.id);
          } else {
            _proposed.remove(clo.id);
          }
        });
      };
      if (widget.proposalLocked) {
        tick = null;
      }
      lines.add(
        Row(
          children: [
            Checkbox(value: _proposed.contains(clo.id), onChanged: tick),
            const Expanded(
              child: Text(
                'Propose for this exam',
                style: AppTextStyles.bodySmall,
              ),
            ),
          ],
        ),
      );
    }
    return lines;
  }

  Widget _editor() {
    return Padding(
      padding: const EdgeInsets.only(bottom: AppSpacing.md),
      child: SectionCard(
        outline: AppColors.primary,
        shadow: false,
        padding: const EdgeInsets.all(AppSpacing.md),
        child: Column(
          children: [
            AppTextField(label: 'Code', controller: _code),
            const SizedBox(height: AppSpacing.xs),
            AppTextField(label: 'Statement', controller: _statement, lines: 3),
            const SizedBox(height: AppSpacing.md),
            Row(
              mainAxisAlignment: MainAxisAlignment.end,
              children: [
                AppButton(
                  label: 'Cancel',
                  variant: AppButtonVariant.light,
                  size: AppButtonSize.small,
                  onPressed: _cancelEdit,
                ),
                const SizedBox(width: AppSpacing.md),
                AppButton(
                  label: 'Done',
                  size: AppButtonSize.small,
                  onPressed: _finishEdit,
                ),
              ],
            ),
          ],
        ),
      ),
    );
  }
}
