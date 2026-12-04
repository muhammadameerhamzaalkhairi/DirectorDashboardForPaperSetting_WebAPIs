import 'dart:typed_data';

import '../models/publish_result.dart';
import '../models/workbook_preview.dart';
import 'api_client.dart';
import 'api_config.dart';

// Upload the academic workbook, correct its preview and publish it
// (Data Cell only).
class AcademicImportService {
  AcademicImportService({required this.client});

  // The API refuses larger workbooks.
  static const int maxFileBytes = 10 * 1024 * 1024;

  static const String _base = '/api/datacell/academic-imports/previews';

  final ApiClient client;

  Future<WorkbookPreview> upload(String fileName, Uint8List bytes) async {
    return WorkbookPreview.fromJson(
      await client.upload(_base, fileName, bytes),
    );
  }

  // Changes only the columns that are sent. Returns the checked preview.
  Future<WorkbookPreview> updateRow(
    String previewId,
    String sheet,
    int rowNumber,
    Map<String, String> changes,
  ) async {
    return WorkbookPreview.fromJson(
      await client.put('$_base/$previewId/sheets/$sheet/rows/$rowNumber', {
        'values': changes,
      }),
    );
  }

  Future<WorkbookPreview> deleteRow(
    String previewId,
    String sheet,
    int rowNumber,
  ) async {
    return WorkbookPreview.fromJson(
      await client.delete('$_base/$previewId/sheets/$sheet/rows/$rowNumber'),
    );
  }

  // The preview checked against the database as it is now.
  Future<WorkbookPreview> load(String previewId) async {
    return WorkbookPreview.fromJson(await client.get('$_base/$previewId'));
  }

  // Saves the preview into the database. Repeating it for the same preview
  // returns the first result and adds nothing twice.
  Future<PublishResult> publish(String previewId) async {
    return PublishResult.fromJson(
      await client.post(
        '$_base/$previewId/publish',
        timeout: ApiConfig.publishTimeout,
      ),
    );
  }

  // Throws the preview away on the server.
  Future<void> discard(String previewId) async {
    await client.delete('$_base/$previewId');
  }
}
