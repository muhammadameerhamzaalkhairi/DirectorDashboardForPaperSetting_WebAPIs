import 'dart:typed_data';

import '../models/datesheet_preview.dart';
import 'api_client.dart';
import 'api_config.dart';

// Upload a datesheet, check what was read from it and make it the current exam
// (Data Cell only).
class DatesheetService {
  DatesheetService({required this.client});

  // The API refuses larger datesheets.
  static const int maxFileBytes = 5 * 1024 * 1024;

  static const String _base = '/api/datacell/datesheets/previews';

  final ApiClient client;

  Future<DatesheetPreview> upload(String fileName, Uint8List bytes) async {
    return DatesheetPreview.fromJson(
      await client.upload(_base, fileName, bytes),
    );
  }

  // The preview checked against the database as it is now.
  Future<DatesheetPreview> load(String previewId) async {
    return DatesheetPreview.fromJson(await client.get('$_base/$previewId'));
  }

  // "Confirm & Set Current". Repeating it for the same preview returns the
  // first result.
  Future<DatesheetResult> confirm(String previewId) async {
    return DatesheetResult.fromJson(
      await client.post(
        '$_base/$previewId/confirm',
        timeout: ApiConfig.longTimeout,
      ),
    );
  }
}
