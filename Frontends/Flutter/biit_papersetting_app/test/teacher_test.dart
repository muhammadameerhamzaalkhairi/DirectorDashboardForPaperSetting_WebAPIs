import 'dart:convert';

import 'package:flutter/rendering.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:material_ui/material_ui.dart';

import 'package:biit_papersetting_app/models/course_exam.dart';
import 'package:biit_papersetting_app/screens/teacher/teacher_clo_panel.dart';
import 'package:biit_papersetting_app/screens/teacher/teacher_coverage_panel.dart';
import 'package:biit_papersetting_app/screens/teacher/teacher_details_panel.dart';
import 'package:biit_papersetting_app/services/api_client.dart';
import 'package:biit_papersetting_app/services/app_session.dart';
import 'package:biit_papersetting_app/services/auth_service.dart';
import 'package:biit_papersetting_app/widgets/shared/card_action_row.dart';
import 'package:biit_papersetting_app/widgets/shared/status_badge.dart';

import 'hod_test.dart' show open, press;
import 'import_test.dart' show loadFont;

CourseExam exam() {
  return CourseExam(
    courseExamId: 10,
    offeringId: 3,
    courseCode: 'CS-301',
    courseTitle: 'Data Structures',
    sessionName: 'Fall 2026',
    examType: 'Mid',
    departmentCode: 'CS',
    scopeLocked: false,
    isCurrentExam: true,
    confirmedCloCount: 0,
    proposalCount: 0,
  );
}

// A pretend API for a teacher with sections A and B.
class FakeTeacherApi {
  bool locked = false;
  // Saving section B is refused.
  bool refuseB = false;
  final List<String> writes = [];
  final List<Map<String, dynamic>> bodies = [];
  final List<Map<String, dynamic>> clos = [
    {'cloId': 1, 'cloCode': 'CLO-1', 'cloStatement': 'Explain lists.'},
  ];
  Set<int> proposed = {};

  Map<String, dynamic> coverage() {
    return {
      'scopeLocked': locked,
      'topics': [
        {'topicId': 1, 'topicTitle': 'Loops', 'weekNumber': 1},
        {'topicId': 2, 'topicTitle': 'While loop', 'parentTopicId': 1},
        {'topicId': 3, 'topicTitle': 'Sorting', 'weekNumber': 2},
      ],
      'mySections': [
        {
          'teachingAssignmentId': 21,
          'sectionName': 'Section A',
          'submissionStatus': 'DRAFT',
          'topics': [
            {'topicId': 3, 'status': 'IN_PROGRESS'},
          ],
        },
        {
          'teachingAssignmentId': 22,
          'sectionName': 'Section B',
          'submissionStatus': 'DRAFT',
          'topics': <dynamic>[],
        },
      ],
    };
  }

  Map<String, dynamic> cloAnswer() {
    final List<Map<String, dynamic>> items = [];
    for (final Map<String, dynamic> clo in clos) {
      final bool mine = proposed.contains(clo['cloId']);
      items.add({
        ...clo,
        'proposedBy': <dynamic>[],
        'proposedByMe': mine,
        'confirmed': false,
        'preselected': mine,
      });
    }
    return {
      'exam': {
        'courseExamId': 10,
        'offeringId': 3,
        'courseCode': 'CS-301',
        'courseTitle': 'Data Structures',
        'sessionName': 'Fall 2026',
        'examType': 'Mid',
        'leadDepartmentCode': 'CS',
        'scopeLocked': locked,
        'isCurrentExam': true,
        'confirmedCloCount': 0,
        'proposalCount': 0,
      },
      'clos': items,
    };
  }

  Map<String, dynamic> matrix() {
    return {
      'sections': [
        {
          'teachingAssignmentId': 21,
          'sectionName': 'Section A',
          'teacherUserId': 5,
          'teacherName': 'Sample Teacher',
          'submissionStatus': 'DRAFT',
        },
      ],
      'topics': [
        {
          'topicId': 1,
          'topicTitle': 'Loops',
          'statusBySection': {'21': 'NOT_STARTED'},
        },
      ],
      'commonTopics': <dynamic>[],
      'scopeLocked': false,
      'readiness': {
        'canStartDrafting': false,
        'reasons': ['The HOD has not assigned a setter.'],
      },
    };
  }

  AuthService auth() {
    final http.Client client = MockClient((http.Request request) async {
      final String path = request.url.path;
      Map<String, dynamic> body = {};
      if (request.method != 'GET') {
        writes.add('${request.method} $path');
        body = jsonDecode(request.body) as Map<String, dynamic>;
        bodies.add(body);
      }
      if (path.startsWith('/api/course-exams/')) {
        return answer(matrix());
      }
      if (path.endsWith('/coverage')) {
        return answer(coverage());
      }
      if (path.endsWith('/coverage/22') && refuseB) {
        return http.Response(
          jsonEncode({'message': 'This section is not assigned to you.'}),
          403,
        );
      }
      if (path.contains('/coverage/')) {
        return answer(coverage());
      }
      if (path.endsWith('/clo-proposal')) {
        proposed = {};
        for (final dynamic id in body['cloIds'] as List<dynamic>) {
          proposed.add(id as int);
        }
        return answer(cloAnswer());
      }
      if (path.endsWith('/clos')) {
        if (request.method == 'POST') {
          clos.add({'cloId': 2, ...body});
        }
        return answer(cloAnswer());
      }
      return http.Response('{}', 404);
    });
    return AuthService(
      client: ApiClient(session: AppSession(), httpClient: client),
    );
  }

  http.Response answer(Object body) {
    return http.Response(jsonEncode(body), 200);
  }
}

void main() {
  setUpAll(loadFont);

  testWidgets('the three course actions fit a narrow phone', (
    WidgetTester tester,
  ) async {
    await open(
      tester,
      CardActionRow(
        onInfo: () {},
        actions: [
          CardAction('CLO', () {}),
          CardAction('Topics', () {}),
          CardAction('Workspace', () {}, icon: Icons.arrow_forward),
        ],
      ),
    );
    for (final String label in ['CLO', 'Topics', 'Workspace']) {
      final RenderParagraph text = tester.renderObject<RenderParagraph>(
        find.text(label),
      );
      expect(text.didExceedMaxLines, false, reason: label);
    }
  });

  testWidgets('submitting covers subtopics and keeps other records', (
    WidgetTester tester,
  ) async {
    final FakeTeacherApi api = FakeTeacherApi();
    await open(tester, TeacherCoveragePanel(auth: api.auth(), exam: exam()));
    await press(tester, find.byType(Checkbox).at(2));
    await press(tester, find.text('Submit your marked topics'));
    expect(api.writes, ['PUT /api/teacher/course-exams/10/coverage/21']);
    expect(api.bodies.single, {
      'topics': [
        {'topicId': 1, 'status': 'COVERED'},
        {'topicId': 2, 'status': 'COVERED'},
        {'topicId': 3, 'status': 'IN_PROGRESS'},
      ],
      'submit': true,
    });
    expect(tester.takeException(), isNull);
  });

  testWidgets('a refused section is named after the saved one', (
    WidgetTester tester,
  ) async {
    final FakeTeacherApi api = FakeTeacherApi();
    api.refuseB = true;
    await open(tester, TeacherCoveragePanel(auth: api.auth(), exam: exam()));
    // "Apply to all sections", then one topic.
    await press(tester, find.byType(Checkbox).first);
    await press(tester, find.byType(Checkbox).at(2));
    await press(tester, find.text('Submit your marked topics'));
    expect(
      find.text(
        'Submitted Section A. Section B: This section is not assigned to you.',
      ),
      findsOneWidget,
    );
    expect(tester.takeException(), isNull);
  });

  testWidgets('locked coverage cannot be submitted', (
    WidgetTester tester,
  ) async {
    final FakeTeacherApi api = FakeTeacherApi();
    api.locked = true;
    await open(tester, TeacherCoveragePanel(auth: api.auth(), exam: exam()));
    expect(
      find.text('Topic coverage is locked and cannot be changed.'),
      findsOneWidget,
    );
    await tester.tap(find.text('Submit your marked topics'));
    await tester.pumpAndSettle();
    expect(api.writes, isEmpty);
  });

  testWidgets('a new CLO is added once and proposed', (
    WidgetTester tester,
  ) async {
    final FakeTeacherApi api = FakeTeacherApi();
    await open(tester, TeacherCloPanel(auth: api.auth(), exam: exam()));
    await press(tester, find.text('Add CLO'));
    await tester.enterText(find.byType(TextField).last, 'Apply sorting.');
    await press(tester, find.text('Done'));
    await press(tester, find.byType(Checkbox).last);
    await press(tester, find.text('Save CLO changes'));
    expect(api.writes, [
      'POST /api/teacher/course-exams/10/clos',
      'PUT /api/teacher/course-exams/10/clo-proposal',
    ]);
    expect(api.bodies.last, {
      'cloIds': [2],
    });
    expect(tester.takeException(), isNull);
  });

  testWidgets('course details explain what blocks drafting', (
    WidgetTester tester,
  ) async {
    final FakeTeacherApi api = FakeTeacherApi();
    await open(
      tester,
      TeacherDetailsPanel(
        auth: api.auth(),
        exam: exam(),
        statusLabel: 'Setter not assigned',
        statusTone: StatusTone.neutral,
      ),
    );
    expect(find.text('The HOD has not assigned a setter.'), findsOneWidget);
    expect(find.text('0 of 1 teachers marked their topics.'), findsOneWidget);
    expect(find.text('Send Reminder'), findsNothing);
    expect(tester.takeException(), isNull);
  });
}
