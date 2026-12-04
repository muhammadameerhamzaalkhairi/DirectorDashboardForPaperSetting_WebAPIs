import 'dart:convert';

import 'package:flutter/services.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:material_ui/material_ui.dart';

import 'package:biit_papersetting_app/main.dart';

// A pretend API for a Data Cell user with made-up data.
class FakeDataCellApi {
  // No approved or received papers.
  bool empty = false;
  // The receipt lists answer with a server error.
  bool broken = false;
  String savedName = 'Sample Officer';
  Map<String, dynamic>? lastSaved;

  http.Client client() {
    return MockClient((http.Request request) async {
      final String path = request.url.path;
      if (path == '/api/auth/login') {
        final Map<String, dynamic> role = {
          'userRoleId': 1,
          'roleCode': 'DATA_CELL',
        };
        return answer({
          'sessionId': 'sample-session',
          'session': {
            'userId': 1,
            'fullName': savedName,
            'email': 'officer@example.com',
            'activeRole': role,
            'roles': [role],
          },
        });
      }
      if (path == '/api/profile') {
        if (request.method == 'PUT') {
          lastSaved = jsonDecode(request.body) as Map<String, dynamic>;
          savedName = lastSaved!['fullName'] as String;
        }
        return answer({
          'userId': 1,
          'fullName': savedName,
          'email': 'officer@example.com',
          'hasPhoto': false,
          'phoneNumber': '0300 0000000',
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
        return answer({'unreadCount': 1, 'items': []});
      }
      if (path.startsWith('/api/datacell/receipts') && broken) {
        return http.Response(
          jsonEncode({'code': 'SERVER_ERROR', 'message': 'Something failed.'}),
          500,
        );
      }
      if (path == '/api/datacell/receipts/pending') {
        if (empty) {
          return answer([]);
        }
        return answer([
          {
            'paperId': 1,
            'courseCode': 'CS-301',
            'courseTitle': 'Data Structures',
            'examType': 'Mid',
            'setterName': 'Sample Setter',
          },
        ]);
      }
      if (path == '/api/datacell/receipts') {
        if (empty) {
          return answer([]);
        }
        return answer([
          {
            'paperId': 2,
            'courseCode': 'CS-302',
            'examType': 'Mid',
            'receipt': {'deliveredBy': 'Sample Teacher'},
          },
        ]);
      }
      return http.Response('', 204);
    });
  }

  http.Response answer(Object body) {
    return http.Response(jsonEncode(body), 200);
  }
}

Future<void> tapText(WidgetTester tester, String text) async {
  final Finder target = find.text(text).last;
  await tester.ensureVisible(target);
  await tester.tap(target);
  await tester.pumpAndSettle();
}

Future<void> openDataCell(WidgetTester tester, FakeDataCellApi api) async {
  // A phone-sized window.
  tester.view.devicePixelRatio = 1;
  tester.view.physicalSize = const Size(360, 760);
  addTearDown(tester.view.reset);
  await tester.pumpWidget(BiitApp(httpClient: api.client()));
  await tester.enterText(
    find.byType(TextFormField).first,
    'officer@example.com',
  );
  await tester.enterText(find.byType(TextFormField).last, 'sample');
  await tapText(tester, 'Sign in');
}

// The real font, so that text takes the same room as in the app.
Future<void> loadFont() async {
  final FontLoader inter = FontLoader('Inter');
  for (final String name in ['Regular', 'Medium', 'SemiBold', 'Bold']) {
    final ByteData data = await rootBundle.load(
      'assets/fonts/Inter_18pt-$name.ttf',
    );
    inter.addFont(Future<ByteData>.value(data));
  }
  await inter.load();
}

void main() {
  setUpAll(loadFont);

  testWidgets('Home shows the session, counts, filters and search', (
    WidgetTester tester,
  ) async {
    await openDataCell(tester, FakeDataCellApi());
    expect(find.text('Fall 2026 - Mid Term'), findsOneWidget);
    expect(find.text('1/2'), findsOneWidget);
    expect(find.text('Data Structures'), findsOneWidget);
    expect(find.text('CS-302'), findsOneWidget);

    // Filter chips. The first match is the chip, the others are badges.
    await tester.tap(find.text('Not Submitted').first);
    await tester.pumpAndSettle();
    expect(find.text('CS-302'), findsNothing);
    await tapText(tester, 'All');

    // Expanding a waiting paper shows "Submit".
    await tapText(tester, 'Data Structures');
    expect(find.text('Submit'), findsOneWidget);

    await tester.enterText(find.byType(TextField).first, 'zzz');
    await tester.pumpAndSettle();
    expect(find.text('No matching papers'), findsOneWidget);
  });

  testWidgets('Bottom bar opens Import and Profile', (
    WidgetTester tester,
  ) async {
    await openDataCell(tester, FakeDataCellApi());
    await tapText(tester, 'Import');
    expect(find.text('Import Academic Data'), findsOneWidget);
    await tapText(tester, 'Profile');
    expect(find.text('Preference & Settings'), findsOneWidget);

    // Session settings are read-only.
    await tapText(tester, 'Session Settings');
    expect(find.text('Fall 2026 - Mid Term'), findsOneWidget);
    expect(find.text('Save session'), findsNothing);
    await tapText(tester, 'Close');

    await tapText(tester, 'Home');
    expect(find.text('Data Structures'), findsOneWidget);
  });

  testWidgets('Edit profile saves only name and phone', (
    WidgetTester tester,
  ) async {
    final FakeDataCellApi api = FakeDataCellApi();
    await openDataCell(tester, api);
    await tapText(tester, 'Profile');
    await tapText(tester, 'Edit');
    expect(find.text('Edit Profile'), findsOneWidget);

    // An empty name is refused.
    await tester.enterText(find.byType(TextFormField).first, '');
    await tapText(tester, 'Save Changes');
    expect(find.text('Enter your full name.'), findsOneWidget);
    expect(api.lastSaved, isNull);

    await tester.enterText(find.byType(TextFormField).first, 'New Name');
    await tapText(tester, 'Save Changes');
    expect(api.lastSaved!.keys.toList(), ['fullName', 'phoneNumber']);
    expect(find.text('New Name'), findsOneWidget);
  });

  testWidgets('Empty and failed lists are explained', (
    WidgetTester tester,
  ) async {
    final FakeDataCellApi api = FakeDataCellApi();
    api.broken = true;
    await openDataCell(tester, api);
    expect(find.text('Something went wrong'), findsOneWidget);

    api.broken = false;
    api.empty = true;
    await tapText(tester, 'Try again');
    expect(find.text('No approved papers yet'), findsOneWidget);
  });
}
