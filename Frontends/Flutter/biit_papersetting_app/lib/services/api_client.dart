import 'dart:async';
import 'dart:convert';
import 'dart:typed_data';

import 'package:http/http.dart' as http;

import 'api_config.dart';
import 'api_exception.dart';
import 'app_session.dart';

// Sends requests to the Web API. It adds the X-Session-Id header, turns error
// answers into ApiException and reports an ended session.
class ApiClient {
  ApiClient({required this.session, http.Client? httpClient})
    : _http = httpClient ?? http.Client();

  static const String sessionHeader = 'X-Session-Id';

  final AppSession session;
  final http.Client _http;

  // Called once when the server says the current session is no longer valid.
  void Function(String message)? onSessionEnded;

  // GET that answers with a JSON object.
  Future<Map<String, dynamic>> get(String path) async {
    final http.Response response = await _send(_request('GET', path, null));
    return _readObject(response);
  }

  // GET that answers with a JSON array.
  Future<List<dynamic>> getList(String path) async {
    final http.Response response = await _send(_request('GET', path, null));
    final dynamic decoded = _decode(response);
    if (decoded is List<dynamic>) {
      return decoded;
    }
    throw _unexpected(response.statusCode);
  }

  // GET for a file, for example a profile photo.
  Future<Uint8List> getBytes(String path) async {
    final http.Response response = await _send(_request('GET', path, null));
    return response.bodyBytes;
  }

  // POST with an optional JSON body. An empty answer gives an empty map.
  // Set watchSession to false when a 401 must not count as "session ended".
  Future<Map<String, dynamic>> post(
    String path, {
    Map<String, dynamic>? body,
    bool watchSession = true,
    Duration timeout = ApiConfig.timeout,
  }) async {
    final http.Response response = await _send(
      _request('POST', path, body),
      watchSession: watchSession,
      timeout: timeout,
    );
    return _readObject(response);
  }

  // PUT with a JSON body.
  Future<Map<String, dynamic>> put(
    String path,
    Map<String, dynamic> body,
  ) async {
    final http.Response response = await _send(
      _request('PUT', path, body),
      timeout: ApiConfig.longTimeout,
    );
    return _readObject(response);
  }

  Future<Map<String, dynamic>> delete(String path) async {
    final http.Response response = await _send(
      _request('DELETE', path, null),
      timeout: ApiConfig.longTimeout,
    );
    return _readObject(response);
  }

  // POST of one file as multipart/form-data in the field "file", with
  // optional extra text fields.
  Future<Map<String, dynamic>> upload(
    String path,
    String fileName,
    Uint8List bytes, {
    Map<String, String> fields = const {},
  }) async {
    final http.MultipartRequest request = http.MultipartRequest(
      'POST',
      Uri.parse('${ApiConfig.baseUrl}$path'),
    );
    request.fields.addAll(fields);
    request.files.add(
      http.MultipartFile.fromBytes('file', bytes, filename: fileName),
    );
    final http.Response response = await _send(
      request,
      timeout: ApiConfig.longTimeout,
    );
    return _readObject(response);
  }

  http.Request _request(
    String method,
    String path,
    Map<String, dynamic>? body,
  ) {
    final http.Request request = http.Request(
      method,
      Uri.parse('${ApiConfig.baseUrl}$path'),
    );
    if (body != null) {
      request.headers['Content-Type'] = 'application/json';
      request.body = jsonEncode(body);
    }
    return request;
  }

  // Sends any request. Returns only successful answers.
  Future<http.Response> _send(
    http.BaseRequest request, {
    bool watchSession = true,
    Duration timeout = ApiConfig.timeout,
  }) async {
    request.headers['Accept'] = 'application/json';
    // Remember which session this request used.
    final String? sentSessionId = session.sessionId;
    if (sentSessionId != null) {
      request.headers[sessionHeader] = sentSessionId;
    }

    http.Response response;
    try {
      final http.StreamedResponse streamed = await _http
          .send(request)
          .timeout(timeout);
      response = await http.Response.fromStream(streamed).timeout(timeout);
    } on TimeoutException {
      throw ApiException(
        message: 'The server took too long to answer. Try again.',
      );
    } on Exception {
      // Server not running, wrong address or blocked by the browser.
      throw ApiException(
        message:
            'Cannot reach the server. Check that the API is running at '
            '${ApiConfig.baseUrl}.',
      );
    }

    if (response.statusCode >= 200 && response.statusCode < 300) {
      return response;
    }

    final ApiException error = _readError(response);
    // An answer for an older session must not sign out a newer one.
    final bool sessionEnded =
        response.statusCode == 401 &&
        sentSessionId != null &&
        sentSessionId == session.sessionId;
    if (watchSession && sessionEnded) {
      session.clear();
      final void Function(String message)? listener = onSessionEnded;
      if (listener != null) {
        listener(error.message);
      }
    }
    throw error;
  }

  // Null when the body is not JSON.
  dynamic _decode(http.Response response) {
    try {
      return jsonDecode(utf8.decode(response.bodyBytes));
    } on FormatException {
      // For example an HTML page from a wrong address.
      return null;
    }
  }

  Map<String, dynamic> _readObject(http.Response response) {
    if (response.body.isEmpty) {
      return {};
    }
    final dynamic decoded = _decode(response);
    if (decoded is Map<String, dynamic>) {
      return decoded;
    }
    throw _unexpected(response.statusCode);
  }

  ApiException _unexpected(int statusCode) {
    return ApiException(
      message: 'The server sent an unexpected answer.',
      statusCode: statusCode,
    );
  }

  // Reads the API's ErrorResponse: code, message and field errors.
  ApiException _readError(http.Response response) {
    final int statusCode = response.statusCode;
    String message = 'The request failed (error $statusCode).';
    String code = '';
    String summary = '';
    final List<String> details = [];
    final dynamic data = _decode(response);
    if (data is Map<String, dynamic>) {
      if (data['message'] is String) {
        message = data['message'] as String;
        summary = message;
      }
      if (data['code'] is String) {
        code = data['code'] as String;
      }
      // Validation failures: show the first field message, it is more precise.
      final dynamic errors = data['errors'];
      if (errors is Map<String, dynamic>) {
        // A version conflict also sends the new token here. It is not a
        // message for the user.
        errors.remove('currentRowVersion');
      }
      if (errors is Map<String, dynamic> && errors.isNotEmpty) {
        final dynamic first = errors.values.first;
        if (first is List<dynamic> && first.isNotEmpty) {
          message = first.first.toString();
        }
        for (final String key in errors.keys.cast<String>()) {
          final dynamic texts = errors[key];
          if (texts is List<dynamic>) {
            for (final dynamic text in texts) {
              details.add('$key: $text');
            }
          }
        }
      }
    }
    return ApiException(
      message: message,
      statusCode: statusCode,
      code: code,
      summary: summary,
      details: details,
    );
  }
}
