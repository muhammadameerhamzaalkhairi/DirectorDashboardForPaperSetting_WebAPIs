import 'dart:convert';

import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:material_ui/material_ui.dart';

import 'package:biit_papersetting_app/screens/hod/hod_assign_tab.dart';
import 'package:biit_papersetting_app/screens/hod/hod_clo_tab.dart';
import 'package:biit_papersetting_app/services/api_client.dart';
import 'package:biit_papersetting_app/services/app_session.dart';
import 'package:biit_papersetting_app/services/auth_service.dart';
import 'package:biit_papersetting_app/theme/app_theme.dart';

import 'import_test.dart' show loadFont;

// A pretend API with one course that has only a Mid exam.
class FakeHodApi {
  int? setter;
  bool confirmed = false;
  // Saving the setter answers "not allowed".
  bool refuse = false;
  final List<String> writes = [];
  Map<String, dynamic>? lastBody;

  Map<String, dynamic> exam() {
    Map<String, dynamic>? current;
    if (setter != null) {
      current = {'userId': setter, 'fullName': 'Sample Teacher'};
    }
    int confirmedCount = 0;
    if (confirmed) {
      confirmedCount = 1;
    }
    return {
      'courseExamId': 10,
      'offeringId': 3,
      'courseCode': 'CS-301',
      'courseTitle': 'Data Structures',
      'sessionName': 'Fall 2026',
      'examType': 'Mid',
      'leadDepartmentCode': 'CS',
      'scopeLocked': false,
      'isCurrentExam': true,
      'confirmedCloCount': confirmedCount,
      'proposalCount': 1,
      'setter': current,
    };
  }

  Map<String, dynamic> planning() {
    return {
      'exam': exam(),
      'setterChoices': [
        {
          'teacherUserId': 7,
          'fullName': 'Sample Teacher',
          'sections': ['A'],
        },
      ],
      'defaultSetterUserId': 7,
      'clos': [
        {
          'cloId': 1,
          'cloCode': 'CLO-1',
          'cloStatement': 'Explain lists.',
          'proposedBy': ['Sample Teacher'],
          'confirmed': confirmed,
          'preselected': true,
        },
      ],
    };
  }

  AuthService auth() {
    final http.Client client = MockClient((http.Request request) async {
      final String path = request.url.path;
      if (request.method != 'GET') {
        writes.add('${request.method} $path');
        lastBody = jsonDecode(request.body) as Map<String, dynamic>;
      }
      if (path == '/api/planning/course-exams') {
        return answer([exam()]);
      }
      if (path.endsWith('/planning')) {
        return answer(planning());
      }
      if (path.endsWith('/setter')) {
        if (refuse) {
          return http.Response(
            jsonEncode({
              'code': 'FORBIDDEN',
              'message': 'This course is led by another department.',
            }),
            403,
          );
        }
        setter = 7;
        return answer(planning());
      }
      if (path.endsWith('/clos')) {
        confirmed = true;
        return answer(planning());
      }
      if (path.endsWith('/course-exams')) {
        return http.Response(
          jsonEncode({
            'code': 'CONFLICT',
            'message': 'Fall 2026 has no Final exam cycle yet.',
          }),
          409,
        );
      }
      return http.Response('{}', 404);
    });
    final AppSession session = AppSession();
    return AuthService(
      client: ApiClient(session: session, httpClient: client),
    );
  }

  http.Response answer(Object body) {
    return http.Response(jsonEncode(body), 200);
  }
}

Future<void> open(WidgetTester tester, Widget tab) async {
  tester.view.physicalSize = const Size(360, 760);
  tester.view.devicePixelRatio = 1;
  addTearDown(tester.view.reset);
  await tester.pumpWidget(
    MaterialApp(
      theme: AppTheme.light(),
      home: Scaffold(body: tab),
    ),
  );
  await tester.pumpAndSettle();
}

Future<void> press(WidgetTester tester, Finder finder) async {
  await tester.ensureVisible(finder);
  await tester.pumpAndSettle();
  await tester.tap(finder);
  await tester.pumpAndSettle();
}

void main() {
  setUpAll(loadFont);

  testWidgets('assigning saves the setter and the CLOs', (
    WidgetTester tester,
  ) async {
    final FakeHodApi api = FakeHodApi();
    await open(tester, HodAssignTab(auth: api.auth()));
    expect(find.text('Pending Assignment'), findsOneWidget);
    await press(tester, find.text('Data Structures'));
    // The Final is not planned yet.
    expect(find.text('Not planned yet'), findsOneWidget);
    expect(api.writes, isEmpty);

    await press(tester, find.text('Save Assignment'));
    expect(api.writes, [
      'PUT /api/hod/course-exams/10/setter',
      'PUT /api/hod/course-exams/10/clos',
    ]);
    expect(api.lastBody, {
      'cloIds': [1],
    });
    expect(find.text('Assigned'), findsWidgets);
    expect(find.text('Assignment saved.'), findsOneWidget);
    expect(tester.takeException(), isNull);
  });

  testWidgets('refused saves and invalid plans are explained', (
    WidgetTester tester,
  ) async {
    final FakeHodApi api = FakeHodApi();
    api.refuse = true;
    await open(tester, HodAssignTab(auth: api.auth()));
    await press(tester, find.text('Data Structures'));
    await press(tester, find.text('Save Assignment'));
    expect(
      find.text('Mid Term: This course is led by another department.'),
      findsOneWidget,
    );
    expect(find.text('Pending Assignment'), findsOneWidget);

    await press(tester, find.text('Plan exam'));
    await press(tester, find.widgetWithText(ElevatedButton, 'Plan exam').last);
    expect(find.text('Enter a number from 1 to 1000.'), findsOneWidget);
    await tester.enterText(find.byType(TextFormField).at(0), '50');
    await tester.enterText(find.byType(TextFormField).at(1), '180');
    await press(tester, find.widgetWithText(ElevatedButton, 'Plan exam').last);
    expect(find.textContaining('no Final exam cycle'), findsOneWidget);
    await press(tester, find.text('Cancel'));
    expect(find.text('Not planned yet'), findsOneWidget);
    expect(api.lastBody, {
      'examType': 'Final',
      'requiredMarks': 50,
      'durationMinutes': 180,
    });
    expect(tester.takeException(), isNull);
  });

  testWidgets('CLO rules: closing the picker approves nothing', (
    WidgetTester tester,
  ) async {
    final FakeHodApi api = FakeHodApi();
    await open(tester, HodCloTab(auth: api.auth()));
    await press(tester, find.text('Data Structures'));
    expect(find.text('Explain lists.'), findsOneWidget);

    await press(tester, find.text('Request Changes'));
    await press(tester, find.text('Done'));
    expect(api.writes, isEmpty);

    await press(tester, find.text('Approved').last);
    await press(tester, find.text('Approve'));
    expect(api.writes, ['PUT /api/hod/course-exams/10/clos']);
    expect(find.text('CLOs approved.'), findsOneWidget);
    expect(tester.takeException(), isNull);
  });
}
