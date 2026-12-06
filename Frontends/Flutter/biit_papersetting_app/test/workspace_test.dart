import 'dart:convert';

import 'package:biit_papersetting_app/models/course_exam.dart';
import 'package:biit_papersetting_app/models/session_info.dart';
import 'package:biit_papersetting_app/models/workspace.dart';
import 'package:biit_papersetting_app/screens/teacher/question_form.dart';
import 'package:biit_papersetting_app/screens/teacher/workspace_screen.dart';
import 'package:biit_papersetting_app/services/api_client.dart';
import 'package:biit_papersetting_app/services/app_session.dart';
import 'package:biit_papersetting_app/services/auth_service.dart';
import 'package:biit_papersetting_app/theme/app_theme.dart';
import 'package:biit_papersetting_app/widgets/shared/status_badge.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:material_ui/material_ui.dart';

import 'hod_test.dart';
import 'import_test.dart';

// The paper workspace against a fake API.
class FakeWorkspaceApi {
  // Requests that changed something, as "METHOD path body".
  final List<String> writes = [];
  String rowVersion = 'AAAAAAAAB9E=';
  bool stale = false;
  bool drafted = true;
  bool setter = true;
  final List<Map<String, dynamic>> main = [];
  bool available = true;
  final List<Map<String, dynamic>> assignments = [];
  // Director comments returned for the paper version.
  final List<Map<String, dynamic>> comments = [];

  Map<String, dynamic> assignment(int order, {bool mine = false}) {
    return {
      'questionAssignmentId': 50,
      'sortOrder': order,
      'teacherUserId': 85,
      'teacherName': 'Dr. Sana',
      'isMine': mine,
    };
  }

  Map<String, dynamic> question(int id, String text, double marks) {
    return {
      'paperItemId': id,
      'placement': 'MAIN',
      'sortOrder': id,
      'questionVersionId': id,
      'prompt': text,
      'difficulty': 'EASY',
      'authorName': 'Test Setter',
      'marks': marks,
      'canEdit': setter,
      'parts': [
        {
          'key': 1,
          'kind': 'ITEM',
          'label': 'Q',
          'text': text,
          'topicId': 7,
          'marks': marks,
          'difficulty': 'EASY',
        },
      ],
      'cloMappings': [
        {'examCloId': 3, 'cloCode': 'CLO-1', 'partKey': null},
      ],
      'attachments': <dynamic>[],
    };
  }

  http.Response answer(Object body, [int status = 200]) {
    return http.Response(
      jsonEncode(body),
      status,
      headers: {'content-type': 'application/json'},
    );
  }

  Future<http.Response> handle(http.Request request) async {
    final String path = request.url.path;
    if (request.method == 'GET') {
      if (path == '/api/papers/6/versions') {
        if (!drafted) {
          return answer({'message': 'This paper has no draft yet.'}, 404);
        }
        return answer([
          {'paperVersionId': 20},
        ]);
      }
      if (path == '/api/paper-versions/20/workspace') {
        double total = 0;
        for (final Map<String, dynamic> item in main) {
          total = total + (item['marks'] as double);
        }
        return answer({
          'paperVersionId': 20,
          'paperStatus': 'DRAFT',
          'courseCode': 'CAI-361',
          'courseTitle': 'Neural Networks',
          'isEditable': true,
          'isSetter': setter,
          'isContributor': true,
          'rowVersion': rowVersion,
          'requiredMarks': 30,
          'mainMarks': total,
          'commonTopics': [
            {'topicId': 7, 'topicTitle': 'Perceptrons', 'weekNumber': 1},
          ],
          'examClos': [
            {'examCloId': 3, 'cloCode': 'CLO-1', 'cloStatement': 'Describe.'},
          ],
          'mainItems': main,
          'extraItems': <dynamic>[],
          'trashCount': 0,
          'assignmentsAvailable': available,
          'assignments': assignments,
          'assignableTeachers': setter
              ? [
                  {'userId': 85, 'fullName': 'Dr. Sana'},
                  {'userId': 86, 'fullName': 'Mr. Bilal'},
                ]
              : <dynamic>[],
        });
      }
      if (path == '/api/paper-versions/20/comments') {
        return answer(comments);
      }
      return answer({'message': 'Not found.'}, 404);
    }
    String target = path;
    if (request.url.hasQuery) {
      target = '$path?${request.url.query}';
    }
    writes.add('${request.method} $target ${request.body}');
    if (path == '/api/teacher/papers/6/drafts') {
      return answer({
        'code': 'DRAFTING_BLOCKED',
        'message': 'Drafting cannot start yet.',
        'errors': {
          'Drafting': ['Coverage not submitted for BSCS-5D.'],
        },
      }, 409);
    }
    if (stale) {
      return answer({
        'code': 'VERSION_CONFLICT',
        'message': 'Someone else changed this draft.',
        'errors': {
          'currentRowVersion': ['AAAAAAAAB/I='],
        },
      }, 409);
    }
    if (path.contains('question-assignments')) {
      assignments.clear();
      if (request.method != 'DELETE') {
        assignments.add(assignment(main.length + 1));
      }
      return answer({'rowVersion': rowVersion, 'questionAssignmentId': 50});
    }
    return answer({'rowVersion': rowVersion, 'paperItemId': 1});
  }
}

Widget workspace(FakeWorkspaceApi api) {
  final AppSession session = AppSession();
  session.start(
    'test-session',
    SessionInfo(
      userId: 84,
      fullName: 'Test Setter',
      email: 'setter@example.test',
      activeRole: null,
      roles: const [],
    ),
  );
  final AuthService auth = AuthService(
    client: ApiClient(session: session, httpClient: MockClient(api.handle)),
  );
  return MaterialApp(
    theme: AppTheme.light(),
    home: WorkspaceScreen(
      auth: auth,
      exam: CourseExam(
        courseExamId: 3,
        offeringId: 2,
        courseCode: 'CAI-361',
        courseTitle: 'Neural Networks',
        sessionName: 'Fall 2026',
        examType: 'Mid',
        departmentCode: 'AI',
        scopeLocked: true,
        isCurrentExam: true,
        confirmedCloCount: 1,
        proposalCount: 1,
        paperId: 6,
        paperStatus: 'DRAFT',
        setterUserId: 84,
        setterName: 'Test Setter',
      ),
      statusLabel: 'Create a Paper',
      statusTone: StatusTone.success,
    ),
  );
}

// Opens the screen on a narrow phone, where overflowing rows fail the test.
Future<void> show(WidgetTester tester, FakeWorkspaceApi api) async {
  tester.view.physicalSize = const Size(360, 760);
  tester.view.devicePixelRatio = 1;
  addTearDown(tester.view.reset);
  await tester.pumpWidget(workspace(api));
  await tester.pumpAndSettle();
}

Future<void> fillQuestion(WidgetTester tester) async {
  await press(tester, find.byType(DropdownButton<int>));
  await tester.tap(find.text('Perceptrons').last);
  await tester.pumpAndSettle();
  await press(tester, find.text('Easy'));
  final Finder fields = find.byType(TextFormField);
  // Set Marks, then the question.
  await tester.enterText(fields.at(0), '10');
  await tester.enterText(fields.at(1), 'Explain a perceptron.');
  await tester.pumpAndSettle();
}

void main() {
  setUpAll(loadFont);

  test('a question with parts and sub-parts gets ordered keys', () {
    final QuestionForm form = QuestionForm();
    form.text.text = 'Answer both.';
    form.difficulty = 'Medium';
    form.cloIds = {3};
    final PartForm first = PartForm(topicId: 7, difficulty: 'Easy');
    first.text.text = 'Security basics';
    for (final String text in ['Define it.', 'Describe it.']) {
      final PartForm sub = PartForm(
        topicId: 7,
        difficulty: 'Hard',
        cloIds: {3},
      );
      sub.text.text = text;
      sub.marks.text = '2.5';
      first.subParts.add(sub);
    }
    form.parts.add(first);
    expect(form.problem(), isNull);
    expect(form.total, 5);
    final Map<String, dynamic> body = form.request('token', 'MAIN');
    final List<dynamic> parts = body['parts'] as List<dynamic>;
    expect(parts[0]['kind'], 'GROUP');
    expect(parts[0]['label'], '(a)');
    expect(parts[0].containsKey('marks'), false);
    expect(parts[2]['key'], 3);
    expect(parts[2]['parentKey'], 1);
    expect(parts[2]['label'], 'ii');
    expect(parts[2]['difficulty'], 'HARD');
    expect((body['cloMappings'] as List<dynamic>).length, 3);
    form.dispose();
  });

  test('marks need at most two decimals', () {
    final QuestionForm form = QuestionForm();
    form.text.text = 'Q';
    form.topicId = 7;
    form.difficulty = 'Easy';
    form.marks.text = '2.555';
    expect(form.problem(), contains('two decimals'));
    form.marks.text = '0';
    expect(form.problem(), isNotNull);
    form.marks.text = '2.55';
    expect(form.problem(), isNull);
    form.dispose();
  });

  test('a saved single part opens as a question without parts', () {
    final FakeWorkspaceApi api = FakeWorkspaceApi();
    final QuestionForm form = QuestionForm.from(
      WorkspaceItem.fromJson(api.question(1, 'Define bias.', 4)),
    );
    expect(form.parts, isEmpty);
    expect(form.text.text, 'Define bias.');
    expect(form.marks.text, '4');
    expect(form.cloIds, {3});
    form.dispose();
  });

  testWidgets('the setter writes a new question; Assign needs a server', (
    WidgetTester tester,
  ) async {
    final FakeWorkspaceApi api = FakeWorkspaceApi();
    api.available = false;
    await show(tester, api);
    expect(find.text('No questions yet'), findsOneWidget);
    await press(tester, find.byTooltip('Add question'));
    final ElevatedButton assign = tester.widget<ElevatedButton>(
      find.widgetWithText(ElevatedButton, 'Assign'),
    );
    expect(assign.onPressed, isNull);
    await press(tester, find.text('Create myself'));
    await press(tester, find.text('Save Changes'));
    expect(find.text('Write the question.'), findsOneWidget);
    expect(api.writes, isEmpty);
    await fillQuestion(tester);
    api.main.add(api.question(1, 'Explain a perceptron.', 10));
    await press(tester, find.text('Save Changes'));
    expect(
      api.writes.single,
      startsWith('POST /api/paper-versions/20/questions'),
    );
    expect(api.writes.single, contains('"placement":"MAIN"'));
    expect(api.writes.single, contains('"label":"Q"'));
    expect(api.writes.single, contains('"marks":10.0'));
    expect(find.text('1 questions · 10/30 marks'), findsOneWidget);
    expect(tester.takeException(), isNull);
  });

  testWidgets('a stale save keeps the text and offers the latest version', (
    WidgetTester tester,
  ) async {
    final FakeWorkspaceApi api = FakeWorkspaceApi();
    api.main.add(api.question(1, 'Define bias.', 10));
    api.stale = true;
    await show(tester, api);
    await press(tester, find.byTooltip('Edit'));
    await tester.enterText(
      find.byType(TextFormField).at(1),
      'Define variance.',
    );
    await press(tester, find.text('Save Changes'));
    expect(find.text('Someone else changed this draft.'), findsOneWidget);
    api.stale = false;
    api.rowVersion = 'AAAAAAAAB/I=';
    await press(tester, find.text('Get latest version'));
    expect(find.text('Define variance.'), findsOneWidget);
    await press(tester, find.text('Save Changes'));
    expect(api.writes.last, contains('"expectedRowVersion":"AAAAAAAAB/I="'));
    expect(api.writes.last, contains('Define variance.'));
  });

  testWidgets('the Comments tab shows Director feedback and OK resolves it', (
    WidgetTester tester,
  ) async {
    final FakeWorkspaceApi api = FakeWorkspaceApi();
    api.main.add(api.question(1, 'Define bias.', 10));
    api.comments.add({
      'commentId': 9,
      'paperItemId': 1,
      'text': 'Define the term.',
      'authorName': 'Prof. Director',
      'authorUserId': 2,
      'createdAtUtc': '2026-12-06T10:00:00Z',
      'resolvedAtUtc': null,
      'replies': <dynamic>[],
    });
    api.comments.add({
      'commentId': 10,
      'paperItemId': 2,
      'text': 'About another question.',
      'authorName': 'Prof. Director',
      'authorUserId': 2,
      'createdAtUtc': '2026-12-06T10:00:00Z',
      'resolvedAtUtc': null,
      'replies': <dynamic>[],
    });
    await show(tester, api);
    await press(tester, find.byTooltip('Edit'));
    await press(tester, find.text('Comments'));
    expect(find.text('Define the term.'), findsOneWidget);
    expect(find.text('About another question.'), findsNothing);
    await press(tester, find.text('OK'));
    expect(
      api.writes.last,
      contains('POST /api/paper-versions/20/comments/9/resolve'),
    );
  });

  testWidgets('removing a question offers Extras and sends the row version', (
    WidgetTester tester,
  ) async {
    final FakeWorkspaceApi api = FakeWorkspaceApi();
    api.main.add(api.question(1, 'Define bias.', 10));
    await show(tester, api);
    await press(tester, find.byTooltip('Remove'));
    await press(tester, find.text('Move to Extras'));
    expect(api.writes.single, contains('/items/1/placement'));
    expect(api.writes.single, contains('"placement":"EXTRA"'));
    expect(api.writes.single, contains('"expectedRowVersion"'));
  });

  testWidgets('blocked drafting shows the server reasons', (
    WidgetTester tester,
  ) async {
    final FakeWorkspaceApi api = FakeWorkspaceApi();
    api.drafted = false;
    await show(tester, api);
    await press(tester, find.text('Start drafting'));
    await press(tester, find.text('Start'));
    expect(find.text('Coverage not submitted for BSCS-5D.'), findsOneWidget);
  });

  testWidgets('a contributor cannot reorder, remove or add to the paper', (
    WidgetTester tester,
  ) async {
    final FakeWorkspaceApi api = FakeWorkspaceApi();
    api.setter = false;
    api.main.add(api.question(1, 'Define bias.', 10));
    await show(tester, api);
    expect(find.byTooltip('Add question'), findsNothing);
    expect(find.byTooltip('Remove'), findsNothing);
    expect(find.byTooltip('Edit'), findsNothing);
    expect(find.text('Proceed to Decision'), findsNothing);
    await press(tester, find.text('Extra Questions'));
    expect(find.byTooltip('Add question'), findsOneWidget);
  });

  testWidgets('the setter assigns, changes and removes a question', (
    WidgetTester tester,
  ) async {
    final FakeWorkspaceApi api = FakeWorkspaceApi();
    await show(tester, api);
    await press(tester, find.byTooltip('Add question'));
    final Finder assign = find.widgetWithText(ElevatedButton, 'Assign');
    expect(tester.widget<ElevatedButton>(assign).onPressed, isNull);
    await press(tester, find.byType(DropdownButton<int>));
    await tester.tap(find.text('Dr. Sana').last);
    await tester.pumpAndSettle();
    await press(tester, assign);
    expect(
      api.writes.single,
      startsWith('POST /api/paper-versions/20/question-assignments'),
    );
    expect(api.writes.single, contains('"teacherUserId":85'));
    expect(find.textContaining('1 assigned'), findsOneWidget);
    final Finder change = find.widgetWithText(ElevatedButton, 'Change');
    expect(tester.widget<ElevatedButton>(change).onPressed, isNull);
    await press(tester, find.byType(DropdownButton<int>));
    await tester.tap(find.text('Mr. Bilal').last);
    await tester.pumpAndSettle();
    await press(tester, change);
    expect(api.writes.last, startsWith('PUT '));
    expect(api.writes.last, contains('/question-assignments/50'));
    expect(api.writes.last, contains('"teacherUserId":86'));
    await press(tester, find.byTooltip('Remove'));
    await press(tester, find.widgetWithText(ElevatedButton, 'Remove'));
    expect(api.writes.last, startsWith('DELETE '));
    expect(api.writes.last, contains('expectedRowVersion=AAAAAAAAB9E%3D'));
    expect(find.text('No questions yet'), findsOneWidget);
    expect(tester.takeException(), isNull);
  });

  testWidgets('the assigned teacher writes into the assigned place', (
    WidgetTester tester,
  ) async {
    final FakeWorkspaceApi api = FakeWorkspaceApi();
    api.setter = false;
    api.main.add(api.question(1, 'Define bias.', 10));
    api.assignments.add(api.assignment(2, mine: true));
    await show(tester, api);
    expect(find.textContaining('is assigned to you'), findsOneWidget);
    expect(find.text('Change'), findsNothing);
    expect(find.byTooltip('Remove'), findsNothing);
    await press(tester, find.text('Write question'));
    await fillQuestion(tester);
    await press(tester, find.text('Save Changes'));
    expect(api.writes.single, contains('"questionAssignmentId":50'));
    expect(api.writes.single, contains('"placement":"MAIN"'));
    expect(tester.takeException(), isNull);
  });
}
