import 'package:material_ui/material_ui.dart';

import '../../theme/app_colors.dart';
import '../../theme/app_dimensions.dart';
import '../../theme/app_typography.dart';
import '../shared/section_card.dart';
import '../shared/state_views.dart';

// One row of the preview: its cell texts and an optional problem.
class PreviewRow {
  const PreviewRow(this.cells, {this.problem, this.note});

  // Same order and length as the table's columns.
  final List<String> cells;
  // Validation message; a row with a problem is highlighted red.
  final String? problem;
  // A message that does not block the import.
  final String? note;
}

// The table of uploaded rows with edit and delete buttons. Wide tables scroll
// sideways. For long sheets the screen should pass one page of rows at a time.
//
// Used in: workbook preview.
class PreviewTable extends StatelessWidget {
  const PreviewTable({
    super.key,
    required this.columns,
    required this.rows,
    this.onEdit,
    this.onDelete,
  });

  final List<String> columns;
  final List<PreviewRow> rows;
  // Receive the index of the row in the rows list.
  final ValueChanged<int>? onEdit;
  final ValueChanged<int>? onDelete;

  static const double _actionWidth = 96;
  static const double _cellWidth = 130;
  // Messages wrap here, so they can be read without scrolling sideways.
  static const double _messageWidth = 270;

  @override
  Widget build(BuildContext context) {
    if (rows.isEmpty) {
      return const EmptyState(
        title: 'No rows',
        message: 'This sheet has no rows to import.',
        icon: Icons.table_rows_outlined,
      );
    }
    final bool hasActions = onEdit != null || onDelete != null;
    final List<Widget> lines = [_headerLine(hasActions)];
    for (int index = 0; index < rows.length; index++) {
      lines.add(_rowLine(index, hasActions));
    }
    return SectionCard(
      outline: AppColors.border,
      shadow: false,
      padding: const EdgeInsets.all(AppSpacing.md),
      child: SingleChildScrollView(
        scrollDirection: Axis.horizontal,
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: lines,
        ),
      ),
    );
  }

  Widget _headerLine(bool hasActions) {
    final List<Widget> cells = [];
    if (hasActions) {
      cells.add(_cell('Action', _actionWidth, true));
    }
    for (final String column in columns) {
      cells.add(_cell(column, _cellWidth, true));
    }
    return Padding(
      padding: const EdgeInsets.symmetric(vertical: AppSpacing.xs),
      child: Row(children: cells),
    );
  }

  Widget _rowLine(int index, bool hasActions) {
    final PreviewRow row = rows[index];
    final List<Widget> cells = [];
    if (hasActions) {
      final List<Widget> icons = [];
      if (onEdit != null) {
        icons.add(
          _icon(Icons.edit_outlined, 'Edit row', AppColors.textPrimary, () {
            onEdit!(index);
          }),
        );
      }
      if (onDelete != null) {
        icons.add(
          _icon(Icons.delete_outline, 'Delete row', AppColors.danger, () {
            onDelete!(index);
          }),
        );
      }
      cells.add(
        SizedBox(
          width: _actionWidth,
          child: Row(children: icons),
        ),
      );
    }
    for (final String value in row.cells) {
      cells.add(_cell(value, _cellWidth, false));
    }

    final List<Widget> column = [Row(children: cells)];
    Color fill = Colors.transparent;
    final String? problem = row.problem;
    if (problem != null) {
      fill = AppColors.errorFill;
      column.add(
        Padding(
          padding: const EdgeInsets.all(AppSpacing.xxs),
          child: SizedBox(
            width: _messageWidth,
            child: Text(
              problem,
              style: AppTextStyles.caption.copyWith(color: AppColors.errorText),
            ),
          ),
        ),
      );
    }
    final String? note = row.note;
    if (note != null) {
      column.add(
        Padding(
          padding: const EdgeInsets.all(AppSpacing.xxs),
          child: SizedBox(
            width: _messageWidth,
            child: Text(
              note,
              style: AppTextStyles.caption.copyWith(
                color: AppColors.cautionText,
              ),
            ),
          ),
        ),
      );
    }
    return Container(
      decoration: BoxDecoration(
        color: fill,
        border: const Border(top: BorderSide(color: AppColors.border)),
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: column,
      ),
    );
  }

  Widget _cell(String text, double width, bool header) {
    TextStyle style = AppTextStyles.label;
    if (header) {
      style = style.copyWith(color: AppColors.textSecondary);
    }
    return Container(
      width: width,
      padding: const EdgeInsets.symmetric(
        horizontal: AppSpacing.xxs,
        vertical: AppSpacing.xxs,
      ),
      child: Text(
        text,
        maxLines: 2,
        overflow: TextOverflow.ellipsis,
        style: style,
      ),
    );
  }

  Widget _icon(
    IconData icon,
    String tooltip,
    Color color,
    VoidCallback onPressed,
  ) {
    return IconButton(
      tooltip: tooltip,
      onPressed: onPressed,
      icon: Icon(icon, size: AppSizes.iconSmall, color: color),
    );
  }
}
