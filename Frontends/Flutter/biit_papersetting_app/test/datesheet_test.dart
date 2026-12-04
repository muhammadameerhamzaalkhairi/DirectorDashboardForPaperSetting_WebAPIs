import 'dart:convert';

import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:material_ui/material_ui.dart';

import 'package:biit_papersetting_app/models/datesheet_preview.dart';
import 'package:biit_papersetting_app/screens/data_cell/datesheet_preview_screen.dart';
import 'package:biit_papersetting_app/services/api_client.dart';
import 'package:biit_papersetting_app/services/app_session.dart';
import 'package:biit_papersetting_app/services/datesheet_service.dart';
import 'package:biit_papersetting_app/theme/app_theme.dart';

import 'import_test.dart' show loadFont;

// A made-up datesheet preview.
Map<String, dynamic> datesheetJson(bool wrong) {
  final List<String> errors = [];
  if (wrong) {
    errors.add("Session 'Spring 2030' does not exist.");
  }
  return {
    'previewId': 'sample',
    'fileName': 'sample.xlsx',
    'headingText': 'Mid Exam Date Fall Semester (2026)',
    'sessionName': 'Fall 2026',
    'examType': 'Mid',
    'firstExamDate': '2026-10-05',
    'firstExamDay': 'Monday',
    'firstExamStartTime': '09:00',
    'submissionDueAtLocal': '2026-10-03 09:00',
    'examCycleId': null,
    'currentExam': {'isSet': false},
    'canConfirm': !wrong,
    'errors': errors,
    'warnings': [],
  };
}

Future<void> openDatesheet(
  WidgetTester tester,
  http.Client fake,
  bool wrong,
) async {
  tester.view.physicalSize = const Size(360, 760);
  tester.view.devicePixelRatio = 1;
  addTearDown(tester.view.reset);
  final DatesheetService service = DatesheetService(
    client: ApiClient(session: AppSession(), httpClient: fake),
  );
  await tester.pumpWidget(
    MaterialApp(
      theme: AppTheme.light(),
      home: DatesheetPreviewScreen(
        service: service,
        preview: DatesheetPreview.fromJson(datesheetJson(wrong)),
      ),
    ),
  );
}

void main() {
  // The app font; the default test font is much wider.
  setUpAll(loadFont);

  testWidgets('a datesheet with errors cannot be confirmed', (
    WidgetTester tester,
  ) async {
    final http.Client fake = MockClient((http.Request request) async {
      return http.Response('{}', 500);
    });
    await openDatesheet(tester, fake, true);
    expect(find.textContaining('does not exist'), findsOneWidget);
    final ElevatedButton confirm = tester.widget(
      find.widgetWithText(ElevatedButton, 'Confirm & Set Current'),
    );
    expect(confirm.onPressed, isNull);
    expect(tester.takeException(), isNull);
  });

  testWidgets('confirming sends once and shows the new current exam', (
    WidgetTester tester,
  ) async {
    final List<String> paths = [];
    final http.Client fake = MockClient((http.Request request) async {
      paths.add(request.url.path);
      return http.Response(
        jsonEncode({
          'revisionNumber': 1,
          'examCycleCreated': true,
          'alreadyConfirmed': false,
          'currentExam': {
            'isSet': true,
            'sessionName': 'Fall 2026',
            'examType': 'Mid',
          },
        }),
        200,
      );
    });
    await openDatesheet(tester, fake, false);

    await tester.ensureVisible(find.text('Confirm & Set Current'));
    await tester.tap(find.text('Confirm & Set Current'));
    await tester.pumpAndSettle();
    expect(find.textContaining('exam cycle will be created'), findsOneWidget);
    // Opening the question has changed nothing yet.
    expect(paths, isEmpty);
    await tester.tap(find.text('Confirm'));
    await tester.pumpAndSettle();
    expect(paths, ['/api/datacell/datesheets/previews/sample/confirm']);
    expect(find.text('Date Sheet Confirmed!'), findsOneWidget);
    expect(find.text('Fall 2026 - Mid Term'), findsOneWidget);
    expect(tester.takeException(), isNull);
  });
}
