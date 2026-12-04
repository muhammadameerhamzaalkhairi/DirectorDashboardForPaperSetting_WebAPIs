import 'dart:async';
import 'dart:convert';

import 'package:flutter/services.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:material_ui/material_ui.dart';

import 'package:biit_papersetting_app/models/workbook_preview.dart';
import 'package:biit_papersetting_app/screens/data_cell/workbook_preview_screen.dart';
import 'package:biit_papersetting_app/services/academic_import_service.dart';
import 'package:biit_papersetting_app/services/api_client.dart';
import 'package:biit_papersetting_app/services/app_session.dart';
import 'package:biit_papersetting_app/theme/app_theme.dart';

// A made-up preview: one sheet, 25 rows, the first one optionally wrong.
Map<String, dynamic> previewJson(bool wrong) {
  final List<Map<String, dynamic>> rows = [];
  for (int number = 2; number <= 26; number++) {
    String status = 'new';
    List<Map<String, dynamic>> errors = [];
    if (wrong && number == 2) {
      status = 'error';
      errors = [
        {'column': 'department_name', 'message': 'Enter a name.'},
      ];
    }
    rows.add({
      'rowNumber': number,
      'status': status,
      'values': {'department_code': 'D$number', 'department_name': 'N$number'},
      'errors': errors,
      'warnings': [],
    });
  }
  int errorRows = 0;
  if (wrong) {
    errorRows = 1;
  }
  return {
    'previewId': 'sample',
    'fileName': 'sample.xlsx',
    'canPublish': !wrong,
    'summary': {
      'totalRows': 25,
      'newRows': 25 - errorRows,
      'existingRows': 0,
      'errorRows': errorRows,
      'warningRows': 0,
    },
    'workbookErrors': [],
    'sheets': [
      {
        'name': 'Departments',
        'presentInFile': true,
        'columns': ['department_code', 'department_name'],
        'rowCount': 25,
        'newCount': 25 - errorRows,
        'existingCount': 0,
        'errorCount': errorRows,
        'warningCount': 0,
        'rows': rows,
      },
    ],
  };
}

Future<void> loadFont() async {
  final FontLoader loader = FontLoader('Inter');
  for (final String weight in ['Regular', 'Medium', 'SemiBold', 'Bold']) {
    loader.addFont(rootBundle.load('assets/fonts/Inter_18pt-$weight.ttf'));
  }
  await loader.load();
}

Future<void> openPreview(WidgetTester tester, http.Client fake) async {
  final AcademicImportService service = AcademicImportService(
    client: ApiClient(session: AppSession(), httpClient: fake),
  );
  await tester.pumpWidget(
    MaterialApp(
      theme: AppTheme.light(),
      home: WorkbookPreviewScreen(
        service: service,
        preview: WorkbookPreview.fromJson(previewJson(false)),
      ),
    ),
  );
}

void main() {
  setUpAll(loadFont);

  testWidgets('a wrong row is corrected and long sheets are paged', (
    WidgetTester tester,
  ) async {
    tester.view.physicalSize = const Size(360, 760);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.reset);

    final List<String> calls = [];
    Map<String, dynamic>? sent;
    final http.Client fake = MockClient((http.Request request) async {
      calls.add(request.method);
      if (request.method == 'PUT') {
        sent = jsonDecode(request.body) as Map<String, dynamic>;
      }
      return http.Response(jsonEncode(previewJson(false)), 200);
    });
    final AcademicImportService service = AcademicImportService(
      client: ApiClient(session: AppSession(), httpClient: fake),
    );

    await tester.pumpWidget(
      MaterialApp(
        theme: AppTheme.light(),
        home: WorkbookPreviewScreen(
          service: service,
          preview: WorkbookPreview.fromJson(previewJson(true)),
        ),
      ),
    );
    expect(find.textContaining('to be fixed'), findsOneWidget);
    ElevatedButton confirm = tester.widget(
      find.widgetWithText(ElevatedButton, 'Confirm Import'),
    );
    expect(confirm.onPressed, isNull);

    await tester.tap(find.text('Departments'));
    await tester.pumpAndSettle();
    expect(find.textContaining('Enter a name.'), findsOneWidget);
    await tester.ensureVisible(find.text('Next'));
    expect(find.text('1 to 20 of 25'), findsOneWidget);
    await tester.tap(find.text('Next'));
    await tester.pumpAndSettle();
    expect(find.text('21 to 25 of 25'), findsOneWidget);
    await tester.ensureVisible(find.text('Previous'));
    await tester.tap(find.text('Previous'));
    await tester.pumpAndSettle();

    await tester.ensureVisible(find.byTooltip('Edit row').first);
    await tester.tap(find.byTooltip('Edit row').first);
    await tester.pumpAndSettle();
    await tester.enterText(find.byType(TextFormField).last, 'Fixed name');
    await tester.tap(find.text('Save row'));
    await tester.pumpAndSettle();
    expect(sent, {
      'values': {'department_name': 'Fixed name'},
    });
    confirm = tester.widget(
      find.widgetWithText(ElevatedButton, 'Confirm Import'),
    );
    expect(confirm.onPressed, isNotNull);
    expect(calls, ['PUT']);
    expect(tester.takeException(), isNull);
  });

  testWidgets('publishing sends once and shows the summary', (
    WidgetTester tester,
  ) async {
    tester.view.physicalSize = const Size(360, 760);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.reset);

    int publishes = 0;
    final Completer<http.Response> answer = Completer<http.Response>();
    final http.Client fake = MockClient((http.Request request) {
      publishes++;
      return answer.future;
    });
    await openPreview(tester, fake);

    await tester.tap(find.text('Confirm Import'));
    await tester.pumpAndSettle();
    expect(publishes, 0);
    await tester.tap(find.text('Import'));
    await tester.pump();
    // A second tap while waiting must not send again.
    await tester.tap(find.byType(ElevatedButton).last, warnIfMissed: false);
    await tester.pump();
    expect(publishes, 1);

    answer.complete(
      http.Response(
        jsonEncode({
          'importBatchId': 7,
          'recordsAdded': 25,
          'alreadyPublished': false,
          'roleRequests': [{}],
        }),
        200,
      ),
    );
    await tester.pumpAndSettle();
    expect(find.text('Import Successful!'), findsOneWidget);
    expect(find.text('Records added'), findsOneWidget);
    expect(find.text('Role requests'), findsOneWidget);
    expect(tester.takeException(), isNull);
  });

  testWidgets('a refused publish explains why and shows the new errors', (
    WidgetTester tester,
  ) async {
    tester.view.physicalSize = const Size(360, 760);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.reset);

    final http.Client fake = MockClient((http.Request request) async {
      if (request.method == 'GET') {
        return http.Response(jsonEncode(previewJson(true)), 200);
      }
      return http.Response(
        jsonEncode({
          'code': 'PREVIEW_HAS_ERRORS',
          'message': 'Fix or remove the 1 row(s) with errors.',
          'errors': {
            'Departments row 2': ['department_name: Enter a name.'],
          },
        }),
        409,
      );
    });
    await openPreview(tester, fake);

    await tester.tap(find.text('Confirm Import'));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Import'));
    await tester.pumpAndSettle();
    expect(find.textContaining('Departments row 2'), findsOneWidget);
    await tester.tap(find.text('Cancel'));
    await tester.pumpAndSettle();
    expect(find.textContaining('to be fixed'), findsOneWidget);
    expect(find.text('Import Successful!'), findsNothing);
    expect(tester.takeException(), isNull);
  });
}
