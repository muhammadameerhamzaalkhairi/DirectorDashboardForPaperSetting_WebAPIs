import 'dart:convert';
import 'dart:typed_data';

import 'package:biit_papersetting_app/models/session_info.dart';
import 'package:biit_papersetting_app/screens/data_cell/data_cell_home_tab.dart';
import 'package:biit_papersetting_app/screens/shared/approved_pdf_screen.dart';
import 'package:biit_papersetting_app/services/api_client.dart';
import 'package:biit_papersetting_app/services/app_session.dart';
import 'package:biit_papersetting_app/services/auth_service.dart';
import 'package:biit_papersetting_app/theme/app_theme.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:material_ui/material_ui.dart';

import 'hod_test.dart' show press;
import 'import_test.dart' show loadFont;

// A pretend server for the approved PDF and the sealed-packet receipt.
class FakePrintApi {
  final List<String> writes = [];
  // The paper already has a stored PDF.
  bool stored = false;
  // The server refuses the PDF (for example the caller is not the setter).
  bool forbidden = false;
  // The packet was already received by someone else.
  bool alreadyReceived = false;

  http.Response answer(Object body, [int status = 200]) {
    return http.Response(
      jsonEncode(body),
      status,
      headers: {'content-type': 'application/json'},
    );
  }

  Map<String, dynamic> export() {
    return {
      'printExportId': 9,
      'revisionNumber': 2,
      'fileName': 'CAI-361_Mid_r2.pdf',
      'generatedAtUtc': '2026-12-06T10:00:00Z',
    };
  }

  Future<http.Response> handle(http.Request request) async {
    final String path = request.url.path;
    if (request.method != 'GET') {
      writes.add('${request.method} $path ${request.body}');
    }
    if (path == '/api/papers/6/approved-pdf') {
      if (forbidden) {
        return answer({
          'code': 'FORBIDDEN',
          'message': 'Approved papers are available only to the setter.',
        }, 403);
      }
      if (request.method == 'POST') {
        return answer(export());
      }
      if (stored) {
        return answer([export()]);
      }
      return answer(<dynamic>[]);
    }
    if (path == '/api/print-exports/9/file') {
      return http.Response.bytes(Uint8List.fromList([1, 2, 3, 4]), 200);
    }
    if (path == '/api/profile') {
      return answer({
        'userId': 1,
        'fullName': 'Data Officer',
        'email': 'officer@example.test',
        'hasPhoto': false,
        'designation': 'Data Cell Officer',
        'homeDepartmentCode': 'ADMIN',
      });
    }
    if (path == '/api/exams/current') {
      return answer({
        'isSet': true,
        'sessionName': 'Fall 2026',
        'examType': 'Mid',
      });
    }
    if (path == '/api/notifications') {
      return answer({'unreadCount': 0, 'items': <dynamic>[]});
    }
    if (path == '/api/datacell/receipts/pending') {
      return answer([
        {
          'paperId': 6,
          'courseCode': 'CAI-361',
          'courseTitle': 'Neural Networks',
          'examType': 'Mid',
          'setterUserId': 84,
          'setterName': 'Test Setter',
        },
      ]);
    }
    if (path == '/api/datacell/receipts' && request.method == 'GET') {
      return answer(<dynamic>[]);
    }
    if (path == '/api/staff') {
      return answer([
        {
          'userId': 84,
          'fullName': 'Test Setter',
          'activeRoles': [
            {'roleCode': 'TEACHER'},
          ],
        },
        {
          'userId': 85,
          'fullName': 'Another Teacher',
          'activeRoles': [
            {'roleCode': 'TEACHER'},
          ],
        },
      ]);
    }
    if (path == '/api/datacell/receipts' && request.method == 'POST') {
      if (alreadyReceived) {
        return answer({
          'code': 'CONFLICT',
          'message':
              'The sealed packet for this paper has already been received.',
        }, 409);
      }
      return answer({
        'paperId': 6,
        'paperStatus': 'RECEIVED',
        'receipt': {
          'receiptId': 1,
          'sealStatus': 'SEALED',
          'receivedBy': 'Data Officer',
          'deliveredBy': 'Test Setter',
          'receivedAtUtc': '2026-12-06T10:00:00Z',
          'remarks': null,
        },
      });
    }
    return answer({'message': 'Not found.'}, 404);
  }

  AuthService auth() {
    final AppSession session = AppSession();
    session.start(
      'test-session',
      SessionInfo(
        userId: 1,
        fullName: 'Data Officer',
        email: 'officer@example.test',
        activeRole: null,
        roles: const [],
      ),
    );
    return AuthService(
      client: ApiClient(session: session, httpClient: MockClient(handle)),
    );
  }
}

Future<void> show(WidgetTester tester, Widget page) async {
  tester.view.physicalSize = const Size(360, 760);
  tester.view.devicePixelRatio = 1;
  addTearDown(tester.view.reset);
  await tester.pumpWidget(
    MaterialApp(
      theme: AppTheme.light(),
      home: Scaffold(body: page),
    ),
  );
  await tester.pumpAndSettle();
}

Future<void> openSheet(WidgetTester tester, FakePrintApi api) async {
  await show(tester, DataCellHomeTab(auth: api.auth(), onOpenProfile: () {}));
  await tester.tap(find.text('Neural Networks'));
  await tester.pumpAndSettle();
  await press(tester, find.text('Submit'));
}

void main() {
  setUpAll(loadFont);

  testWidgets('the first open builds the PDF, then downloads it', (
    WidgetTester tester,
  ) async {
    final FakePrintApi api = FakePrintApi();
    await show(
      tester,
      ApprovedPdfScreen(auth: api.auth(), paperId: 6, courseCode: 'CAI-361'),
    );
    expect(api.writes, ['POST /api/papers/6/approved-pdf ']);
    expect(find.text('PDF 4 bytes CAI-361_Mid_r2.pdf'), findsOneWidget);
  });

  testWidgets('a stored PDF is opened without building another', (
    WidgetTester tester,
  ) async {
    final FakePrintApi api = FakePrintApi();
    api.stored = true;
    await show(
      tester,
      ApprovedPdfScreen(auth: api.auth(), paperId: 6, courseCode: 'CAI-361'),
    );
    expect(api.writes, isEmpty);
    expect(find.text('PDF 4 bytes CAI-361_Mid_r2.pdf'), findsOneWidget);
  });

  testWidgets('a refused PDF shows the server message', (
    WidgetTester tester,
  ) async {
    final FakePrintApi api = FakePrintApi();
    api.forbidden = true;
    await show(
      tester,
      ApprovedPdfScreen(auth: api.auth(), paperId: 6, courseCode: 'CAI-361'),
    );
    expect(
      find.text('Approved papers are available only to the setter.'),
      findsOneWidget,
    );
  });

  testWidgets('recording a receipt names the setter and shows the result', (
    WidgetTester tester,
  ) async {
    final FakePrintApi api = FakePrintApi();
    await openSheet(tester, api);
    expect(find.text('Receive Sealed Packet'), findsOneWidget);
    expect(find.text('Test Setter'), findsWidgets);
    await tester.enterText(find.byType(TextField).last, 'Signed.');
    await press(tester, find.text('Confirm Receipt'));
    expect(
      api.writes.last,
      'POST /api/datacell/receipts '
      '{"paperId":6,"deliveredByUserId":84,"remarks":"Signed."}',
    );
    expect(find.text('Paper Received!'), findsOneWidget);
  });

  testWidgets('a packet that was already received stays in the sheet', (
    WidgetTester tester,
  ) async {
    final FakePrintApi api = FakePrintApi();
    api.alreadyReceived = true;
    await openSheet(tester, api);
    await press(tester, find.text('Confirm Receipt'));
    expect(
      find.text('The sealed packet for this paper has already been received.'),
      findsOneWidget,
    );
    expect(find.text('Paper Received!'), findsNothing);
  });
}
