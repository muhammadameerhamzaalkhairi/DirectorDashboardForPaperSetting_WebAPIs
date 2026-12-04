// Where the Web API runs. Another address can be given when starting the app:
// flutter run -d chrome --dart-define=API_BASE_URL=http://localhost:5267
class ApiConfig {
  static const String baseUrl = String.fromEnvironment(
    'API_BASE_URL',
    defaultValue: 'http://localhost:5266',
  );

  // A request that takes longer than this counts as failed.
  static const Duration timeout = Duration(seconds: 20);

  // Uploads and workbook checks may need longer.
  static const Duration longTimeout = Duration(seconds: 90);

  // Publishing a full workbook: the server itself allows up to five minutes.
  static const Duration publishTimeout = Duration(minutes: 6);
}
