import 'package:material_ui/material_ui.dart';

import '../../models/publish_result.dart';
import '../../models/workbook_preview.dart';
import '../../services/academic_import_service.dart';
import '../../services/api_exception.dart';
import '../../theme/app_dimensions.dart';
import '../../widgets/data_cell/import_widgets.dart';
import '../../widgets/data_cell/preview_footer.dart';
import '../../widgets/data_cell/preview_table.dart';
import '../../widgets/data_cell/row_edit_dialog.dart';
import '../../widgets/data_cell/workbook_overview.dart';
import '../../widgets/shared/app_banner.dart';
import '../../widgets/shared/confirm_dialog.dart';
import '../../widgets/shared/filter_chips.dart';
import '../../widgets/shared/headers.dart';
import '../../widgets/shared/result_dialog.dart';
import '../../widgets/shared/segment_tabs.dart';

// "Preview Imported Data": the counts, errors and notes of the uploaded
// workbook. Rows can be corrected or removed; the API checks the whole
// workbook again after every change. "Confirm Import" publishes it.
// The screen closes with true after a successful import.
class WorkbookPreviewScreen extends StatefulWidget {
  const WorkbookPreviewScreen({
    super.key,
    required this.service,
    required this.preview,
  });

  final AcademicImportService service;
  final WorkbookPreview preview;

  @override
  State<WorkbookPreviewScreen> createState() {
    return _WorkbookPreviewScreenState();
  }
}

class _WorkbookPreviewScreenState extends State<WorkbookPreviewScreen> {
  // Long sheets are shown one page at a time.
  static const int _pageSize = 20;
  static const String _accounts = 'Accounts';
  static const String _password = 'password';

  // Positions of the row filter chips.
  static const int _errorRows = 1;
  static const int _noteRows = 2;

  late WorkbookPreview _preview;
  // 0 is "All", the sheets follow.
  int _tab = 0;
  int _filter = 0;
  int _page = 0;
  bool _edited = false;
  // Set once the workbook has been published; nothing can change after that.
  PublishResult? _result;

  @override
  void initState() {
    super.initState();
    _preview = widget.preview;
  }

  void _openTab(int tab) {
    setState(() {
      _tab = tab;
      _filter = 0;
      _page = 0;
    });
  }

  // Used after every successful correction.
  void _showChanged(WorkbookPreview preview) {
    if (!mounted) {
      return;
    }
    setState(() {
      _preview = preview;
      _edited = true;
    });
  }

  Future<void> _editRow(PreviewSheet sheet, SheetRow row) async {
    final Map<String, String> before = {};
    for (final String column in sheet.columns) {
      before[column] = row.values[column] ?? '';
    }
    String? secret;
    if (sheet.name == _accounts) {
      // Write only: left empty it stays as it is.
      secret = _password;
      before[_password] = '';
    }
    await showDialog<bool>(
      context: context,
      barrierDismissible: false,
      builder: (BuildContext dialogContext) {
        return RowEditDialog(
          title: '${sheet.name}, row ${row.rowNumber}',
          values: before,
          secretColumn: secret,
          onSave: (Map<String, String> values) async {
            // Send only the cells that were changed.
            final Map<String, String> changes = {};
            for (final String column in values.keys) {
              if (values[column] != before[column]) {
                changes[column] = values[column]!;
              }
            }
            if (changes.isEmpty) {
              return null;
            }
            try {
              _showChanged(
                await widget.service.updateRow(
                  _preview.previewId,
                  sheet.name,
                  row.rowNumber,
                  changes,
                ),
              );
            } on ApiException catch (error) {
              return error.message;
            }
            return null;
          },
        );
      },
    );
  }

  Future<void> _deleteRow(PreviewSheet sheet, SheetRow row) async {
    await showConfirmDialog(
      context,
      ConfirmDialog(
        title: 'Remove this row?',
        message:
            '${sheet.name}, row ${row.rowNumber} will not be imported. '
            'The Excel file itself is not changed.',
        confirmLabel: 'Remove',
        destructive: true,
        onConfirm: (String comment) async {
          try {
            _showChanged(
              await widget.service.deleteRow(
                _preview.previewId,
                sheet.name,
                row.rowNumber,
              ),
            );
          } on ApiException catch (error) {
            return error.message;
          }
          return null;
        },
      ),
    );
  }

  // Back and "Re-upload File": the preview is thrown away.
  Future<void> _leave() async {
    final NavigatorState navigator = Navigator.of(context);
    if (_result != null) {
      navigator.pop(true);
      return;
    }
    if (_edited) {
      final bool confirmed = await showConfirmDialog(
        context,
        ConfirmDialog(
          title: 'Discard this preview?',
          message: 'Your corrections will be lost.',
          confirmLabel: 'Discard',
          destructive: true,
          onConfirm: (String comment) async {
            return null;
          },
        ),
      );
      if (!confirmed) {
        return;
      }
    }
    try {
      await widget.service.discard(_preview.previewId);
    } on ApiException {
      // The server removes old previews by itself.
    }
    if (mounted) {
      navigator.pop();
    }
  }

  // ---------- Publishing ----------

  Future<void> _confirmImport() async {
    String added = '${_preview.newRows} new rows will be added.';
    if (_preview.newRows == 1) {
      added = '1 new row will be added.';
    }
    if (_preview.newRows == 0) {
      added = 'No new rows will be added.';
    }
    final bool done = await showConfirmDialog(
      context,
      ConfirmDialog(
        title: 'Import into the database?',
        message:
            '$added Rows that are already saved (${_preview.existingRows}) '
            'stay unchanged.',
        helper: 'An import cannot be undone from the app.',
        confirmLabel: 'Import',
        onConfirm: (String comment) async {
          return _publish();
        },
      ),
    );
    final PublishResult? result = _result;
    if (done && result != null && mounted) {
      await _showResult(result);
    }
  }

  // Returns null when it worked, or the message for the confirm dialog.
  Future<String?> _publish() async {
    try {
      final PublishResult result = await widget.service.publish(
        _preview.previewId,
      );
      if (mounted) {
        setState(() {
          _result = result;
        });
      }
      return null;
    } on ApiException catch (error) {
      // The database changed since the last check: show the new errors.
      if (error.code == 'PREVIEW_HAS_ERRORS') {
        await _reload();
        return error.explain();
      }
      // The database refused the workbook and rolled everything back.
      if (error.code == 'PUBLISH_FAILED') {
        return 'Nothing was saved. ${error.explain()}';
      }
      // No answer: the import may or may not have finished.
      if (error.statusCode == 0) {
        return '${error.message} It is safe to try again: the same preview '
            'is never imported twice.';
      }
      return error.message;
    }
  }

  Future<void> _reload() async {
    try {
      final WorkbookPreview preview = await widget.service.load(
        _preview.previewId,
      );
      if (mounted) {
        setState(() {
          _preview = preview;
        });
      }
    } on ApiException {
      // The dialog already shows why publishing failed.
    }
  }

  // New rows of one sheet, 0 when the sheet is not there.
  int _newIn(String sheetName) {
    for (final PreviewSheet sheet in _preview.sheets) {
      if (sheet.name == sheetName) {
        return sheet.newCount;
      }
    }
    return 0;
  }

  Future<void> _showResult(PublishResult result) async {
    final NavigatorState navigator = Navigator.of(context);
    String? message;
    if (result.alreadyPublished) {
      message = 'This file had already been imported. Nothing was added twice.';
    }
    String? footnote;
    if (result.roleRequestCount > 0) {
      footnote = 'Requested roles wait for the Director to grant them.';
    }
    final List<SummaryRow> rows = [
      SummaryRow('Records added', '${result.recordsAdded}'),
      SummaryRow('New accounts', '${_newIn(_accounts)}'),
      SummaryRow('New courses', '${_newIn('Courses')}'),
      SummaryRow('Rows already saved', '${_preview.existingRows}'),
    ];
    if (result.roleRequestCount > 0) {
      rows.add(SummaryRow('Role requests', '${result.roleRequestCount}'));
    }
    final bool? done = await showDialog<bool>(
      context: context,
      barrierDismissible: false,
      builder: (BuildContext dialogContext) {
        return ResultDialog(
          title: 'Import Successful!',
          message: message,
          summaryTitle: 'Import Summary',
          rows: rows,
          footnote: footnote,
          primaryLabel: 'Done',
          onPrimary: () {
            Navigator.pop(dialogContext, true);
          },
        );
      },
    );
    if (done == true && mounted) {
      navigator.pop(true);
    }
  }

  // ---------- Page parts ----------

  List<Widget> _banners() {
    final List<Widget> banners = [];
    if (_result != null) {
      banners.add(
        const AppBanner(
          message: 'This workbook has been imported.',
          tone: BannerTone.success,
        ),
      );
      banners.add(const SizedBox(height: AppSpacing.md));
      return banners;
    }
    for (final String message in _preview.workbookErrors) {
      banners.add(AppBanner(message: message, tone: BannerTone.error));
      banners.add(const SizedBox(height: AppSpacing.sm));
    }
    if (_preview.errorRows > 0) {
      String subject = '${_preview.errorRows} rows need';
      if (_preview.errorRows == 1) {
        subject = '1 row needs';
      }
      banners.add(
        AppBanner(
          message: '$subject to be fixed or removed before importing.',
          tone: BannerTone.error,
        ),
      );
    } else if (_preview.canPublish) {
      String message = 'File checked. Nothing is saved until you confirm.';
      if (_preview.warningRows > 0) {
        message =
            'File checked with ${_preview.warningRows} notes. Nothing is '
            'saved until you confirm.';
      }
      banners.add(AppBanner(message: message, tone: BannerTone.success));
    }
    banners.add(const SizedBox(height: AppSpacing.md));
    return banners;
  }

  List<SheetRow> _filteredRows(PreviewSheet sheet) {
    final List<SheetRow> rows = [];
    for (final SheetRow row in sheet.rows) {
      if (_filter == _errorRows && row.errors.isEmpty) {
        continue;
      }
      if (_filter == _noteRows && row.warnings.isEmpty) {
        continue;
      }
      rows.add(row);
    }
    return rows;
  }

  // One table line: row number with status, then the sheet's cells.
  PreviewRow _tableRow(PreviewSheet sheet, SheetRow row) {
    final List<String> cells = ['${row.rowNumber}\n${row.status}'];
    for (final String column in sheet.columns) {
      cells.add(row.values[column] ?? '');
    }
    if (sheet.name == _accounts) {
      if (row.passwordProvided == true) {
        cells.add('Provided');
      } else {
        cells.add('Missing');
      }
    }
    String? problem;
    if (row.errors.isNotEmpty) {
      problem = row.errors.join('\n');
    }
    String? note;
    if (row.warnings.isNotEmpty) {
      note = row.warnings.join('\n');
    }
    return PreviewRow(cells, problem: problem, note: note);
  }

  List<Widget> _sheetContent(PreviewSheet sheet) {
    final List<SheetRow> rows = _filteredRows(sheet);
    // After a removal the last page may no longer exist.
    int lastPage = 0;
    if (rows.isNotEmpty) {
      lastPage = (rows.length - 1) ~/ _pageSize;
    }
    int page = _page;
    if (page > lastPage) {
      page = lastPage;
    }
    final int first = page * _pageSize;
    int end = first + _pageSize;
    if (end > rows.length) {
      end = rows.length;
    }
    final List<SheetRow> visible = rows.sublist(first, end);

    final List<String> columns = ['Row'];
    columns.addAll(sheet.columns);
    if (sheet.name == _accounts) {
      columns.add(_password);
    }
    final List<PreviewRow> tableRows = [];
    for (final SheetRow row in visible) {
      tableRows.add(_tableRow(sheet, row));
    }

    // After the import the rows can only be read.
    ValueChanged<int>? edit = (int index) {
      _editRow(sheet, visible[index]);
    };
    ValueChanged<int>? delete = (int index) {
      _deleteRow(sheet, visible[index]);
    };
    if (_result != null) {
      edit = null;
      delete = null;
    }

    final List<Widget> content = [
      FilterChipBar(
        options: [
          FilterOption('All rows', count: sheet.rowCount),
          FilterOption('Errors', count: sheet.errorCount),
          FilterOption('Notes', count: sheet.warningCount),
        ],
        selectedIndex: _filter,
        onSelected: (int index) {
          setState(() {
            _filter = index;
            _page = 0;
          });
        },
      ),
      const SizedBox(height: AppSpacing.md),
      PreviewTable(
        // A new key moves the table back to its first column.
        key: ValueKey<String>('${sheet.name} $_filter $page'),
        columns: columns,
        rows: tableRows,
        onEdit: edit,
        onDelete: delete,
      ),
    ];

    if (rows.length > _pageSize) {
      VoidCallback? previous;
      if (page > 0) {
        previous = () {
          setState(() {
            _page = page - 1;
          });
        };
      }
      VoidCallback? next;
      if (page < lastPage) {
        next = () {
          setState(() {
            _page = page + 1;
          });
        };
      }
      content.add(const SizedBox(height: AppSpacing.md));
      content.add(
        PageBar(
          label: '${first + 1} to $end of ${rows.length}',
          onPrevious: previous,
          onNext: next,
        ),
      );
    }
    return content;
  }

  @override
  Widget build(BuildContext context) {
    final List<String> tabs = ['All'];
    for (final PreviewSheet sheet in _preview.sheets) {
      tabs.add('${sheet.name} ${sheet.rowCount}');
    }

    final List<Widget> content = _banners();
    if (_tab == 0) {
      content.add(
        WorkbookOverview(
          sheets: _preview.sheets,
          onOpen: (int index) {
            _openTab(index + 1);
          },
        ),
      );
    } else {
      content.addAll(_sheetContent(_preview.sheets[_tab - 1]));
    }

    VoidCallback? confirm;
    if (_preview.canPublish) {
      confirm = _confirmImport;
    }
    String confirmLabel = 'Confirm Import';
    String leaveLabel = 'Re-upload File';
    if (_result != null) {
      confirm = null;
      confirmLabel = 'Imported';
      leaveLabel = 'Back to Home';
    }

    return Scaffold(
      body: SafeArea(
        child: Column(
          children: [
            ScreenHeader(
              title: 'Preview Imported Data',
              highlight: true,
              onBack: _leave,
            ),
            Padding(
              padding: const EdgeInsets.symmetric(
                horizontal: AppSpacing.screen,
              ),
              child: FileNameRow(
                fileName: _preview.fileName,
                rowCountLabel: '${_preview.totalRows} rows found',
              ),
            ),
            const SizedBox(height: AppSpacing.sm),
            UnderlineTabs(
              labels: tabs,
              selectedIndex: _tab,
              onSelected: _openTab,
            ),
            Expanded(
              child: SingleChildScrollView(
                // Each tab starts at the top.
                key: ValueKey<int>(_tab),
                padding: const EdgeInsets.all(AppSpacing.screen),
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.stretch,
                  children: content,
                ),
              ),
            ),
            PreviewFooter(
              confirmLabel: confirmLabel,
              reuploadLabel: leaveLabel,
              onReupload: _leave,
              onConfirm: confirm,
            ),
          ],
        ),
      ),
    );
  }
}
