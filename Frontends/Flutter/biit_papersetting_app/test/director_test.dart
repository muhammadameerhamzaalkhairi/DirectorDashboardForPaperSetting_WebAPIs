import 'package:biit_papersetting_app/models/session_info.dart';
import 'package:biit_papersetting_app/screens/director/director_home_screen.dart';
import 'package:biit_papersetting_app/screens/director/role_handover_screen.dart';
import 'package:biit_papersetting_app/services/api_client.dart';
import 'package:biit_papersetting_app/services/app_session.dart';
import 'package:biit_papersetting_app/services/auth_service.dart';
import 'package:biit_papersetting_app/theme/app_theme.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:material_ui/material_ui.dart';

import 'hod_test.dart';
import 'import_test.dart';
import 'workspace_test.dart';

// A Director with one submitted paper (CAI-361) and one not submitted (CS-101).
class FakeDirectorApi extends FakeWorkspaceApi {
  // The server refuses to approve.
  bool refuseApprove = false;
  // A handover is running.
  bool handover = false;

  @override
  Future<http.Response> handle(http.Request request) async {
    final String path = request.url.path;
    if (request.method == 'GET') {
      if (path == '/api/profile') {
        return answer({
          'userId': 2,
          'fullName': 'Prof. Director',
          'email': 'director@example.test',
          'hasPhoto': false,
          'designation': 'Director',
          'homeDepartmentCode': 'ADM',
        });
      }
      if (path == '/api/exams/current') {
        return answer({
          'isSet': true,
          'examCycleId': 2,
          'sessionName': 'Fall 2026',
          'examType': 'Mid',
        });
      }
      if (path == '/api/notifications') {
        return answer({'unreadCount': 0, 'items': <dynamic>[]});
      }
      if (path == '/api/planning/course-exams') {
        return answer([
          _exam(3, 'CAI-361', 'Neural Networks', 6, 'SUBMITTED'),
          _exam(4, 'CS-101', 'Programming', 7, 'DRAFT'),
        ]);
      }
      if (path == '/api/reviews/queue') {
        return answer([
          {
            'paperId': 6,
            'submissionId': 11,
            'paperVersionId': 20,
            'revisionNumber': 1,
            'courseCode': 'CAI-361',
            'courseTitle': 'Neural Networks',
            'examType': 'Mid',
            'paperStatus': 'SUBMITTED',
            'setterName': 'Test Setter',
            'submittedAtUtc': '2026-12-05T10:00:00Z',
          },
        ]);
      }
      if (path == '/api/submissions/11') {
        return answer({
          'submissionId': 11,
          'submissionNumber': 1,
          'paperId': 6,
          'paperStatus': 'SUBMITTED',
          'courseCode': 'CAI-361',
          'examType': 'Mid',
          'submittedBy': 'Test Setter',
          'latestReviewVersionId': 20,
          'reviews': <dynamic>[],
        });
      }
      if (path == '/api/paper-versions/20/comments') {
        return answer(<dynamic>[]);
      }
      if (path == '/api/delegations') {
        return answer(_delegations());
      }
      if (path == '/api/staff') {
        return answer([
          {
            'userId': 73,
            'fullName': 'Dr. Sadaf Gull',
            'email': 'a@example.test',
            'isActive': true,
            'hasPhoto': false,
            'activeRoles': [
              {'userRoleId': 1, 'roleCode': 'TEACHER'},
            ],
          },
        ]);
      }
      return super.handle(request);
    }
    String target = path;
    if (request.url.hasQuery) {
      target = '$path?${request.url.query}';
    }
    if (path.startsWith('/api/submissions/11/reviews')) {
      writes.add('${request.method} $target ${request.body}');
      if (refuseApprove) {
        return answer({
          'code': 'CONFLICT',
          'message': 'CLO checks are not all aligned.',
        }, 409);
      }
      return answer({'reviewId': 5});
    }
    if (path.startsWith('/api/submissions/11/versions/20/questions/')) {
      writes.add('${request.method} $target ${request.body}');
      return answer({'paperVersionId': 21, 'rowVersion': rowVersion});
    }
    if (path.endsWith('/viewed') ||
        path.endsWith('/comments') ||
        path.endsWith('/reminders') ||
        path.startsWith('/api/director/delegations')) {
      writes.add('${request.method} $target ${request.body}');
      return answer({'commentId': 9});
    }
    return super.handle(request);
  }

  Map<String, dynamic> _exam(
    int id,
    String code,
    String title,
    int paperId,
    String status,
  ) {
    return {
      'courseExamId': id,
      'offeringId': id,
      'courseCode': code,
      'courseTitle': title,
      'sessionName': 'Fall 2026',
      'examType': 'Mid',
      'leadDepartmentCode': 'CS',
      'scopeLocked': true,
      'isCurrentExam': true,
      'confirmedCloCount': 1,
      'proposalCount': 1,
      'paperId': paperId,
      'paperStatus': status,
      'setter': {'userId': 84, 'fullName': 'Test Setter'},
    };
  }

  List<Map<String, dynamic>> _delegations() {
    final List<Map<String, dynamic>> list = [
      {
        'delegationId': 1,
        'delegateUserId': 72,
        'delegateName': 'Dr. Naseer Ahmed',
        'startsAtLocal': '2026-06-10 00:00',
        'endsAtLocal': '2026-06-15 23:59',
        'status': 'EXPIRED',
      },
    ];
    if (handover) {
      list.add({
        'delegationId': 2,
        'delegateUserId': 73,
        'delegateName': 'Dr. Sadaf Gull',
        'startsAtLocal': '2026-12-01 00:00',
        'endsAtLocal': '2026-12-20 23:59',
        'status': 'ACTIVE',
      });
    }
    return list;
  }
}

AuthService directorAuth(FakeDirectorApi api) {
  final AppSession session = AppSession();
  session.start(
    'test-session',
    SessionInfo(
      userId: 2,
      fullName: 'Prof. Director',
      email: 'director@example.test',
      activeRole: null,
      roles: const [],
    ),
  );
  return AuthService(
    client: ApiClient(session: session, httpClient: MockClient(api.handle)),
  );
}

Future<void> openHome(
  WidgetTester tester,
  FakeDirectorApi api, {
  bool acting = false,
  VoidCallback? onExit,
}) async {
  tester.view.physicalSize = const Size(360, 760);
  tester.view.devicePixelRatio = 1;
  addTearDown(tester.view.reset);
  await tester.pumpWidget(
    MaterialApp(
      theme: AppTheme.light(),
      home: DirectorHomeScreen(
        auth: directorAuth(api),
        acting: acting,
        onExit: onExit,
      ),
    ),
  );
  await tester.pumpAndSettle();
}

Future<void> openReview(WidgetTester tester, FakeDirectorApi api) async {
  api.main.add(api.question(1, 'Define bias.', 10));
  await openHome(tester, api);
  await tester.tap(find.text('Neural Networks'));
  await tester.pumpAndSettle();
  await press(tester, find.text('Review'));
}

void main() {
  setUpAll(loadFont);

  testWidgets('the home lists every paper with its state and actions', (
    WidgetTester tester,
  ) async {
    final FakeDirectorApi api = FakeDirectorApi();
    await openHome(tester, api);
    expect(find.text('Prof. Director'), findsOneWidget);
    expect(find.text('Waiting for review'), findsOneWidget);
    expect(find.text('Not Submitted'), findsWidgets);
    await tester.tap(find.text('Neural Networks'));
    await tester.pumpAndSettle();
    expect(find.text('Review'), findsOneWidget);
    // A reminder is for a paper whose setter has not submitted.
    await tester.tap(find.text('Programming'));
    await tester.pumpAndSettle();
    await press(tester, find.text('Send Reminder'));
    expect(api.writes.last, contains('POST /api/papers/7/reminders'));
    expect(tester.takeException(), isNull);
  });

  testWidgets('approving sends the exact revision that was reviewed', (
    WidgetTester tester,
  ) async {
    final FakeDirectorApi api = FakeDirectorApi();
    await openReview(tester, api);
    expect(find.text('Review Paper'), findsOneWidget);
    expect(find.text('Define bias.'), findsOneWidget);
    await press(tester, find.text('Approved').last);
    expect(find.text('Approve this paper?'), findsOneWidget);
    await press(tester, find.text('Confirm'));
    expect(api.writes.last, contains('POST /api/submissions/11/reviews'));
    expect(api.writes.last, contains('"stage":"DIRECTOR"'));
    expect(api.writes.last, contains('"decision":"APPROVED"'));
    expect(api.writes.last, contains('"reviewedVersionId":20'));
    expect(find.text('Review Paper'), findsNothing);
    expect(find.text('Your decision was saved.'), findsOneWidget);
  });

  testWidgets('an approval the server refuses keeps the review open', (
    WidgetTester tester,
  ) async {
    final FakeDirectorApi api = FakeDirectorApi();
    api.refuseApprove = true;
    await openReview(tester, api);
    await press(tester, find.text('Approved').last);
    await press(tester, find.text('Confirm'));
    expect(find.text('CLO checks are not all aligned.'), findsOneWidget);
    // Cancel returns to the review without a decision.
    await press(tester, find.text('Cancel'));
    expect(find.text('Review Paper'), findsOneWidget);
  });

  testWidgets('Request Changes needs a reason', (WidgetTester tester) async {
    final FakeDirectorApi api = FakeDirectorApi();
    await openReview(tester, api);
    await press(tester, find.text('Request Changes'));
    await press(tester, find.text('Send comment'));
    expect(api.writes.where((String w) => w.contains('/reviews')), isEmpty);
    await tester.enterText(find.byType(TextField).last, 'Fix Q1 marks.');
    await press(tester, find.text('Send comment'));
    expect(api.writes.last, contains('"decision":"CHANGES_REQUESTED"'));
    expect(api.writes.last, contains('Fix Q1 marks.'));
  });

  testWidgets('a comment on a question is sent for that question', (
    WidgetTester tester,
  ) async {
    final FakeDirectorApi api = FakeDirectorApi();
    await openReview(tester, api);
    await press(tester, find.byTooltip('Comment'));
    expect(api.writes.any((String w) => w.contains('/items/1/viewed')), isTrue);
    expect(find.text('Writing Comment'), findsOneWidget);
    await tester.enterText(find.byType(TextField).last, 'Define the term.');
    await press(tester, find.text('Send'));
    expect(api.writes.last, contains('POST /api/paper-versions/20/comments'));
    expect(api.writes.last, contains('"paperItemId":1'));
  });

  testWidgets('an edit asks for a reason and starts a new revision', (
    WidgetTester tester,
  ) async {
    final FakeDirectorApi api = FakeDirectorApi();
    await openReview(tester, api);
    await press(tester, find.byTooltip('Edit'));
    await tester.enterText(find.byType(TextField).last, 'Define bias exactly.');
    await press(tester, find.text('Done'));
    expect(find.text('Save your edit?'), findsOneWidget);
    await tester.enterText(find.byType(TextField).last, 'Clearer wording.');
    await press(tester, find.text('Save edit'));
    expect(
      api.writes.last,
      contains('PUT /api/submissions/11/versions/20/questions/1'),
    );
    expect(api.writes.last, contains('"editReason":"Clearer wording."'));
    expect(api.writes.last, contains('Define bias exactly.'));
    expect(find.textContaining('CLO checks must be repeated'), findsOneWidget);
  });

  testWidgets('an Acting Director works from the review queue', (
    WidgetTester tester,
  ) async {
    final FakeDirectorApi api = FakeDirectorApi();
    bool left = false;
    await openHome(
      tester,
      api,
      acting: true,
      onExit: () {
        left = true;
      },
    );
    expect(find.text('Acting Director'), findsOneWidget);
    await tester.tap(find.text('Neural Networks'));
    await tester.pumpAndSettle();
    expect(find.text('Review'), findsOneWidget);
    // The queue is all an Acting Director can list.
    expect(find.text('Programming'), findsNothing);
    await press(tester, find.text('EXIT'));
    expect(left, isTrue);
  });

  testWidgets('the Director sees and ends a running handover', (
    WidgetTester tester,
  ) async {
    final FakeDirectorApi api = FakeDirectorApi();
    api.handover = true;
    tester.view.physicalSize = const Size(360, 760);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.reset);
    await tester.pumpWidget(
      MaterialApp(
        theme: AppTheme.light(),
        home: RoleHandoverScreen(auth: directorAuth(api)),
      ),
    );
    await tester.pumpAndSettle();
    expect(find.text('Dr. Sadaf Gull'), findsOneWidget);
    expect(find.text('Until 20 Dec 2026'), findsOneWidget);
    expect(find.text('Dr. Naseer Ahmed'), findsOneWidget);
    await press(tester, find.text('End Active Handover'));
    await press(tester, find.text('End Handover'));
    expect(api.writes.last, contains('DELETE /api/director/delegations/2'));
  });
}
