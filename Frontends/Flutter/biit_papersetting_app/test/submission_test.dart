import 'package:biit_papersetting_app/models/session_info.dart';
import 'package:biit_papersetting_app/screens/shared/archived_tab.dart';
import 'package:biit_papersetting_app/services/api_client.dart';
import 'package:biit_papersetting_app/services/app_session.dart';
import 'package:biit_papersetting_app/services/auth_service.dart';
import 'package:biit_papersetting_app/theme/app_theme.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/testing.dart';
import 'package:http/http.dart' as http;
import 'package:material_ui/material_ui.dart';

import 'hod_test.dart';
import 'import_test.dart';
import 'workspace_test.dart';

// Past-paper reuse, similarity and submission against a fake API.
class FakeReviewApi extends FakeWorkspaceApi {
  // Rules of the checklist; a failed rule blocks "Submit Paper".
  bool rulesPass = true;
  // The answer of the submit call: 200, or 409 with a version conflict.
  bool submitConflict = false;
  bool hasMatches = true;

  Map<String, dynamic> source() {
    return {
      'sourceVersionId': 5,
      'courseCode': 'CAI-361',
      'sessionName': 'Spring 2026',
      'examType': 'Mid',
      'revisionNumber': 1,
      'questionCount': 1,
      'marks': 6,
    };
  }

  Map<String, dynamic> match() {
    return {
      'currentItemId': 1,
      'currentQuestionNumber': 6,
      'currentQuestion': 'Define bias.',
      'sourceItemId': 9,
      'sourceVersionId': 5,
      'sourceSessionName': 'Spring 2026',
      'sourceExamType': 'Mid',
      'sourceQuestionNumber': 2,
      'sourceQuestion': 'Define bias.',
      'similarityPercent': 100,
      'summary': 'Q1 is 100% similar to Q2 from Spring 2026 Mid.',
    };
  }

  Map<String, dynamic> report() {
    List<dynamic> sources = [];
    List<dynamic> matches = [];
    if (hasMatches) {
      sources = [
        {
          'sourceVersionId': 5,
          'sessionName': 'Spring 2026',
          'examType': 'Mid',
          'revisionNumber': 1,
          'similarityPercent': 75,
          'matchedCurrentQuestions': 1,
          'currentMainQuestions': 1,
        },
      ];
      matches = [match()];
    }
    return {
      'runId': 3,
      'paperVersionId': 20,
      'mode': 'EXACT',
      'status': 'COMPLETED',
      'sources': sources,
      'matches': matches,
    };
  }

  @override
  Future<http.Response> handle(http.Request request) async {
    final String path = request.url.path;
    final String base = '/api/paper-versions/20';
    if (request.method == 'GET') {
      if (path == '/api/planning/course-exams') {
        return answer([
          {
            'courseExamId': 3,
            'offeringId': 2,
            'courseCode': 'CAI-361',
            'courseTitle': 'Neural Networks',
            'sessionName': 'Fall 2026',
            'examType': 'Mid',
            'leadDepartmentCode': 'AI',
            'scopeLocked': true,
            'isCurrentExam': true,
            'confirmedCloCount': 1,
            'proposalCount': 1,
            'paperId': 6,
            'paperStatus': 'DRAFT',
          },
          {
            'courseExamId': 4,
            'offeringId': 9,
            'courseCode': 'CS-101',
            'courseTitle': 'Programming',
            'sessionName': 'Fall 2026',
            'examType': 'Mid',
            'leadDepartmentCode': 'CS',
            'scopeLocked': false,
            'isCurrentExam': true,
            'confirmedCloCount': 0,
            'proposalCount': 0,
          },
        ]);
      }
      if (path == '/api/papers/6/versions') {
        return answer([
          {'paperVersionId': 20},
        ]);
      }
      if (path == '$base/archive') {
        return answer([source()]);
      }
      if (path == '$base/archive/5/preview') {
        return answer({
          'source': source(),
          'sourceInstructions': 'Answer all questions.',
          'impact': {},
          'questions': [
            {
              'sourceItemId': 9,
              'sourceQuestionNumber': 2,
              'prompt': 'Define variance.',
              'difficulty': 'EASY',
              'marks': 6,
              'imageCount': 0,
              'issues': <dynamic>[],
              'parts': [
                {
                  'key': 1,
                  'kind': 'ITEM',
                  'label': 'Q',
                  'text': 'Show working.',
                  'topicId': 7,
                  'marks': 6,
                  'difficulty': 'EASY',
                },
              ],
              'cloMappings': [
                {'partKey': null, 'sourceCloCode': 'CLO-1', 'examCloId': 3},
              ],
            },
          ],
        });
      }
      if (path == '$base/similarity') {
        return answer([
          {
            'runId': 3,
            'mode': 'EXACT',
            'status': 'COMPLETED',
            'isStale': false,
          },
        ]);
      }
      if (path == '/api/similarity-runs/3') {
        return answer(report());
      }
      if (path == '$base/submission-checklist') {
        return answer({
          'paperVersionId': 20,
          'canSubmit': rulesPass,
          'items': [
            {
              'key': 'marks',
              'label': 'Total marks match',
              'passed': rulesPass,
              'details': rulesPass
                  ? <dynamic>[]
                  : ['Paper has 10 of 30 marks.'],
            },
          ],
        });
      }
      return super.handle(request);
    }
    if (path == '$base/similarity') {
      writes.add('POST $path ${request.body}');
      return answer(report());
    }
    if (path == '$base/archive/5/paste/check') {
      writes.add('POST $path');
      return answer({'canPaste': true, 'problems': {}, 'impact': {}});
    }
    if (path == '$base/archive/5/paste') {
      writes.add('POST $path ${request.body}');
      this.main.add(question(2, 'Define variance.', 6));
      return answer({'rowVersion': rowVersion, 'paperItemId': 2});
    }
    if (path == '$base/submit') {
      writes.add('POST $path ${request.body}');
      if (submitConflict) {
        return answer({
          'code': 'VERSION_CONFLICT',
          'message': 'Someone else changed this draft.',
        }, 409);
      }
      return answer({
        'submissionId': 1,
        'paperId': 6,
        'paperVersionId': 20,
        'revisionNumber': 1,
        'paperStatus': 'SUBMITTED',
      });
    }
    return super.handle(request);
  }
}

// Same as workspace(), but with the review fake.
Future<void> open(WidgetTester tester, FakeReviewApi api) async {
  await show(tester, api);
}

void main() {
  setUpAll(loadFont);

  testWidgets('a similar question shows its past paper under it', (
    WidgetTester tester,
  ) async {
    final FakeReviewApi api = FakeReviewApi();
    api.main.add(api.question(1, 'Define bias.', 10));
    await open(tester, api);
    expect(find.text('Similar with Spring 2026 · Mid · Q2'), findsOneWidget);
    await press(tester, find.text('Similar with Spring 2026 · Mid · Q2'));
    expect(find.text('Archived Paper'), findsOneWidget);
    expect(find.textContaining('Define variance.'), findsOneWidget);
    expect(tester.takeException(), isNull);
  });

  testWidgets('the checklist blocks submitting until every rule passes', (
    WidgetTester tester,
  ) async {
    final FakeReviewApi api = FakeReviewApi();
    api.rulesPass = false;
    api.main.add(api.question(1, 'Define bias.', 10));
    await open(tester, api);
    await press(tester, find.text('Proceed to Decision'));
    expect(find.text('Paper has 10 of 30 marks.'), findsOneWidget);
    final ElevatedButton submit = tester.widget<ElevatedButton>(
      find.widgetWithText(ElevatedButton, 'Submit Paper'),
    );
    expect(submit.onPressed, isNull);
    expect(api.writes, isEmpty);
  });

  testWidgets('a passed checklist submits with the row version', (
    WidgetTester tester,
  ) async {
    final FakeReviewApi api = FakeReviewApi();
    api.main.add(api.question(1, 'Define bias.', 10));
    await open(tester, api);
    await press(tester, find.text('Proceed to Decision'));
    await press(tester, find.text('Submit Paper'));
    expect(api.writes.last, contains('/api/paper-versions/20/submit'));
    expect(api.writes.last, contains('"expectedRowVersion":"AAAAAAAAB9E="'));
    expect(find.text('Paper Submitted!'), findsOneWidget);
    expect(find.text('Submitted for Review'), findsOneWidget);
    expect(find.text('Test Setter'), findsOneWidget);
    await press(tester, find.text('Back to Paper Workspace'));
    expect(find.text('Paper Workspace'), findsOneWidget);
    expect(tester.takeException(), isNull);
  });

  testWidgets('a changed draft asks for a new check before submitting', (
    WidgetTester tester,
  ) async {
    final FakeReviewApi api = FakeReviewApi();
    api.submitConflict = true;
    api.main.add(api.question(1, 'Define bias.', 10));
    await open(tester, api);
    await press(tester, find.text('Proceed to Decision'));
    await press(tester, find.text('Submit Paper'));
    expect(find.textContaining('The paper changed'), findsOneWidget);
    expect(find.text('Check Again'), findsOneWidget);
    expect(find.text('Paper Submitted!'), findsNothing);
  });

  testWidgets('the similarity report lists each past paper with its score', (
    WidgetTester tester,
  ) async {
    final FakeReviewApi api = FakeReviewApi();
    api.main.add(api.question(1, 'Define bias.', 10));
    await open(tester, api);
    await press(tester, find.text('Proceed to Decision'));
    await press(tester, find.text('Similarity Report'));
    expect(find.text('Spring 2026 · Mid'), findsOneWidget);
    expect(find.text('75%'), findsOneWidget);
    expect(find.text('Current questions: Q1'), findsOneWidget);
    expect(
      find.textContaining('Q1 is an exact match of Q2 from Spring 2026 Mid.'),
      findsOneWidget,
    );
    expect(api.writes.first, contains('"mode":"EXACT"'));
  });

  testWidgets('copy a past question, review it and paste it into the paper', (
    WidgetTester tester,
  ) async {
    final FakeReviewApi api = FakeReviewApi();
    api.hasMatches = false;
    api.main.add(api.question(1, 'Define bias.', 10));
    await open(tester, api);
    await press(tester, find.byTooltip('Paste copied questions'));
    expect(find.textContaining('Nothing copied yet'), findsOneWidget);
    await press(tester, find.byTooltip('Copy from past papers'));
    await press(tester, find.text('View'));
    await press(tester, find.text('Copy whole paper'));
    await press(tester, find.byTooltip('Paste copied questions'));
    expect(find.text('Paste Preview'), findsOneWidget);
    expect(find.text('Full Paper: 10 → 16 of 30 marks'), findsOneWidget);
    await press(tester, find.text('Paste into Paper'));
    expect(api.writes.last, contains('/api/paper-versions/20/archive/5/paste'));
    expect(api.writes.last, contains('"sourceItemId":9'));
    // An unedited older question keeps its stem and part text apart.
    expect(api.writes.last, contains('"prompt":"Define variance."'));
    expect(api.writes.last, contains('"text":"Show working."'));
    expect(find.text('2 questions · 16/30 marks'), findsOneWidget);
    expect(tester.takeException(), isNull);
  });

  testWidgets('the Archived tab lists past papers of courses with a draft', (
    WidgetTester tester,
  ) async {
    final FakeReviewApi api = FakeReviewApi();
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
    tester.view.physicalSize = const Size(360, 760);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.reset);
    await tester.pumpWidget(
      MaterialApp(
        theme: AppTheme.light(),
        home: Scaffold(body: ArchivedPapersTab(auth: auth)),
      ),
    );
    await tester.pumpAndSettle();
    expect(find.text('Neural Networks · Spring 2026 · Mid'), findsOneWidget);
    expect(find.text('1 questions • 6 marks'), findsOneWidget);
    // Searching for something else leaves nothing to show.
    await tester.enterText(find.byType(TextField), 'chemistry');
    await tester.pumpAndSettle();
    expect(find.text('No matching papers'), findsOneWidget);
    await tester.enterText(find.byType(TextField), 'neural');
    await tester.pumpAndSettle();
    await press(tester, find.text('View'));
    expect(find.text('Archived Paper'), findsOneWidget);
    expect(find.text('Copy whole paper'), findsNothing);
    expect(tester.takeException(), isNull);
  });
}
