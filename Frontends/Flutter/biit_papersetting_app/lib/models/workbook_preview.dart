// The editable preview of the academic workbook
// (AcademicWorkbookPreviewResponse). Nothing is saved until it is published.

// One row of a sheet.
class SheetRow {
  SheetRow({
    required this.rowNumber,
    required this.status,
    required this.values,
    required this.errors,
    required this.warnings,
    this.passwordProvided,
  });

  // The row number in the Excel sheet.
  final int rowNumber;
  // "new", "existing", "request" or "error".
  final String status;
  // Cell text by column name. Passwords are never included.
  final Map<String, String> values;
  // Must be fixed or removed before publishing.
  final List<String> errors;
  // Notes that do not block publishing.
  final List<String> warnings;
  // Accounts sheet only: whether an initial password was supplied.
  final bool? passwordProvided;

  factory SheetRow.fromJson(Map<String, dynamic> json) {
    final Map<String, String> values = {};
    final Map<String, dynamic> cells = json['values'] as Map<String, dynamic>;
    for (final String column in cells.keys) {
      values[column] = '${cells[column]}';
    }
    return SheetRow(
      rowNumber: json['rowNumber'] as int,
      status: json['status'] as String,
      values: values,
      errors: _messages(json['errors']),
      warnings: _messages(json['warnings']),
      passwordProvided: json['passwordProvided'] as bool?,
    );
  }

  // Turns [{column, message}] into "column: message".
  static List<String> _messages(dynamic list) {
    final List<String> messages = [];
    for (final dynamic item in list as List<dynamic>) {
      final Map<String, dynamic> entry = item as Map<String, dynamic>;
      final String? column = entry['column'] as String?;
      String text = entry['message'] as String;
      if (column != null) {
        text = '$column: $text';
      }
      messages.add(text);
    }
    return messages;
  }
}

// One sheet with its counts.
class PreviewSheet {
  PreviewSheet({
    required this.name,
    required this.presentInFile,
    required this.columns,
    required this.rowCount,
    required this.newCount,
    required this.existingCount,
    required this.errorCount,
    required this.warningCount,
    required this.rows,
  });

  final String name;
  final bool presentInFile;
  final List<String> columns;
  final int rowCount;
  final int newCount;
  final int existingCount;
  final int errorCount;
  final int warningCount;
  final List<SheetRow> rows;

  factory PreviewSheet.fromJson(Map<String, dynamic> json) {
    final List<String> columns = [];
    for (final dynamic column in json['columns'] as List<dynamic>) {
      columns.add(column as String);
    }
    final List<SheetRow> rows = [];
    for (final dynamic row in json['rows'] as List<dynamic>) {
      rows.add(SheetRow.fromJson(row as Map<String, dynamic>));
    }
    return PreviewSheet(
      name: json['name'] as String,
      presentInFile: json['presentInFile'] as bool,
      columns: columns,
      rowCount: json['rowCount'] as int,
      newCount: json['newCount'] as int,
      existingCount: json['existingCount'] as int,
      errorCount: json['errorCount'] as int,
      warningCount: json['warningCount'] as int,
      rows: rows,
    );
  }
}

class WorkbookPreview {
  WorkbookPreview({
    required this.previewId,
    required this.fileName,
    required this.canPublish,
    required this.totalRows,
    required this.newRows,
    required this.existingRows,
    required this.errorRows,
    required this.warningRows,
    required this.workbookErrors,
    required this.sheets,
  });

  final String previewId;
  final String fileName;
  // True only when there are no workbook or row errors.
  final bool canPublish;
  final int totalRows;
  final int newRows;
  final int existingRows;
  final int errorRows;
  final int warningRows;
  // Problems of the whole file, for example a missing sheet.
  final List<String> workbookErrors;
  final List<PreviewSheet> sheets;

  factory WorkbookPreview.fromJson(Map<String, dynamic> json) {
    final Map<String, dynamic> summary =
        json['summary'] as Map<String, dynamic>;
    final List<String> workbookErrors = [];
    for (final dynamic message in json['workbookErrors'] as List<dynamic>) {
      workbookErrors.add(message as String);
    }
    final List<PreviewSheet> sheets = [];
    for (final dynamic sheet in json['sheets'] as List<dynamic>) {
      sheets.add(PreviewSheet.fromJson(sheet as Map<String, dynamic>));
    }
    return WorkbookPreview(
      previewId: json['previewId'] as String,
      fileName: json['fileName'] as String,
      canPublish: json['canPublish'] as bool,
      totalRows: summary['totalRows'] as int,
      newRows: summary['newRows'] as int,
      existingRows: summary['existingRows'] as int,
      errorRows: summary['errorRows'] as int,
      warningRows: summary['warningRows'] as int,
      workbookErrors: workbookErrors,
      sheets: sheets,
    );
  }
}
