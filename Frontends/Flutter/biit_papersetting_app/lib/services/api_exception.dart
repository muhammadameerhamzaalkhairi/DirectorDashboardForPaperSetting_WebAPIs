// A failed API call. The message is safe to show to the user.
class ApiException implements Exception {
  ApiException({
    required this.message,
    this.statusCode = 0,
    this.code = '',
    this.summary = '',
    this.details = const [],
  });

  final String message;
  // The server's general sentence, when it sent one.
  final String summary;
  // Every field or row problem, as "where: what".
  final List<String> details;
  // 0 when no answer arrived at all.
  final int statusCode;
  // The API's error code, for example INVALID_CREDENTIALS.
  final String code;

  // The general sentence and the first few problems, one per line.
  String explain({int problems = 3}) {
    String first = summary;
    if (first.isEmpty) {
      first = message;
    }
    final List<String> lines = [first];
    for (final String detail in details) {
      if (lines.length > problems) {
        break;
      }
      lines.add(detail);
    }
    return lines.join('\n');
  }

  @override
  String toString() {
    return message;
  }
}
