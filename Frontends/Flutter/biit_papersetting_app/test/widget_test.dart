import 'dart:convert';

import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:material_ui/material_ui.dart';

import 'package:biit_papersetting_app/main.dart';
import 'package:biit_papersetting_app/theme/app_colors.dart';

// A made-up signed-in user with two roles.
Map<String, dynamic> sessionJson(int activeRoleId) {
  final List<Map<String, dynamic>> roles = [
    {'userRoleId': 1, 'roleCode': 'DIRECTOR', 'departmentId': 1},
    {'userRoleId': 2, 'roleCode': 'TEACHER', 'departmentId': 1},
  ];
  return {
    'userId': 5,
    'fullName': 'Sample User',
    'email': 'name@example.com',
    'activeRole': roles[activeRoleId - 1],
    'roles': roles,
  };
}

// A pretend API. Setting "ended" makes the server forget the session.
class FakeApi {
  bool ended = false;
  String? lastSessionHeader;

  http.Client client() {
    return MockClient((http.Request request) async {
      lastSessionHeader = request.headers['X-Session-Id'];
      final String path = request.url.path;
      if (path == '/api/auth/login') {
        final Map<String, dynamic> body =
            jsonDecode(request.body) as Map<String, dynamic>;
        if (body['password'] != 'right') {
          return answer(401, {
            'code': 'INVALID_CREDENTIALS',
            'message': 'Email or password is incorrect.',
          });
        }
        return answer(200, {
          'sessionId': 'sample-session',
          'session': sessionJson(1),
        });
      }
      if (ended) {
        return answer(401, {
          'code': 'SIGN_IN_REQUIRED',
          'message': 'Sign in to continue.',
        });
      }
      if (path == '/api/profile') {
        // The role pages behind the switch are tested elsewhere.
        return answer(404, {'message': 'Not part of this test.'});
      }
      if (path == '/api/auth/switch-role') {
        return answer(200, sessionJson(2));
      }
      if (path == '/api/auth/logout') {
        return http.Response('', 204);
      }
      return answer(200, sessionJson(1));
    });
  }

  http.Response answer(int status, Map<String, dynamic> body) {
    return http.Response(jsonEncode(body), status);
  }
}

// Presses the button with this text.
Future<void> press(WidgetTester tester, String label) async {
  final Finder button = find.widgetWithText(ElevatedButton, label).last;
  await tester.ensureVisible(button);
  await tester.tap(button);
  await tester.pumpAndSettle();
}

// Types the two values and presses "Sign in".
Future<void> signIn(WidgetTester tester, String password) async {
  await tester.enterText(find.byType(TextFormField).first, 'name@example.com');
  await tester.enterText(find.byType(TextFormField).last, password);
  await press(tester, 'Sign in');
}

// Opens the "More options" menu of the Profile tab.
Future<void> openProfileMenu(WidgetTester tester) async {
  await tester.tap(find.text('Profile'));
  await tester.pumpAndSettle();
  await tester.tap(find.byTooltip('More options'));
  await tester.pumpAndSettle();
}

void main() {
  testWidgets('App starts at Login with the BIIT theme', (
    WidgetTester tester,
  ) async {
    await tester.pumpWidget(const BiitApp());

    expect(find.text('WELCOME BACK'), findsOneWidget);

    // The central theme must be applied to the first screen.
    final BuildContext context = tester.element(find.byType(Scaffold));
    final ThemeData theme = Theme.of(context);
    expect(theme.colorScheme.primary, AppColors.primary);
    expect(theme.scaffoldBackgroundColor, AppColors.background);
    expect(theme.textTheme.bodyMedium?.fontFamily, 'Inter');
  });

  testWidgets('Login asks for a valid email and a password', (
    WidgetTester tester,
  ) async {
    await tester.pumpWidget(const BiitApp());
    await press(tester, 'Sign in');
    expect(find.text('Enter your email.'), findsOneWidget);
    expect(find.text('Enter your password.'), findsOneWidget);

    await tester.enterText(find.byType(TextFormField).first, 'name');
    await press(tester, 'Sign in');
    expect(
      find.text('Enter a full email address, for example name@biit.edu.pk.'),
      findsOneWidget,
    );
  });

  testWidgets('Wrong password stays on Login with a message', (
    WidgetTester tester,
  ) async {
    await tester.pumpWidget(BiitApp(httpClient: FakeApi().client()));
    await signIn(tester, 'wrong');
    expect(find.text('Email or password is incorrect.'), findsOneWidget);
    expect(find.text('WELCOME BACK'), findsOneWidget);
  });

  testWidgets('Sign in routes by role and switches role', (
    WidgetTester tester,
  ) async {
    final FakeApi api = FakeApi();
    await tester.pumpWidget(BiitApp(httpClient: api.client()));
    await signIn(tester, 'right');
    // The Director shell has a Courses tab; the Teacher shell has not.
    expect(find.text('Courses'), findsOneWidget);

    await openProfileMenu(tester);
    expect(find.text('Switch to Teacher'), findsOneWidget);
    await tester.tap(find.text('Switch to Teacher'));
    await tester.pumpAndSettle();
    expect(api.lastSessionHeader, 'sample-session');
    expect(find.text('Courses'), findsNothing);
    expect(find.text('Archived'), findsOneWidget);
  });

  testWidgets('Signing out returns to Login', (WidgetTester tester) async {
    await tester.pumpWidget(BiitApp(httpClient: FakeApi().client()));
    await signIn(tester, 'right');

    await openProfileMenu(tester);
    await tester.tap(find.text('Log out'));
    await tester.pumpAndSettle();
    // The question asks again before the session ends.
    await press(tester, 'Sign out');
    expect(find.text('WELCOME BACK'), findsOneWidget);
  });

  testWidgets('An ended session returns to Login', (WidgetTester tester) async {
    final FakeApi api = FakeApi();
    await tester.pumpWidget(BiitApp(httpClient: api.client()));
    await signIn(tester, 'right');

    // Opening Profile asks the server, which has forgotten the session.
    api.ended = true;
    await tester.tap(find.text('Profile'));
    await tester.pumpAndSettle();
    expect(find.text('WELCOME BACK'), findsOneWidget);
    expect(find.text('Sign in to continue.'), findsOneWidget);
  });

  testWidgets('An HOD who is also a Teacher chooses a role after sign-in', (
    WidgetTester tester,
  ) async {
    final List<Map<String, dynamic>> roles = [
      {'userRoleId': 1, 'roleCode': 'TEACHER', 'departmentId': 1},
      {'userRoleId': 2, 'roleCode': 'HOD', 'departmentId': 1},
    ];
    // The server starts this user on the Teacher role, as in the real data.
    Map<String, dynamic> user(int active) {
      return {
        'userId': 5,
        'fullName': 'Sample HOD',
        'email': 'name@example.com',
        'activeRole': roles[active],
        'roles': roles,
      };
    }

    final List<String> switched = [];
    final MockClient client = MockClient((http.Request request) async {
      final String path = request.url.path;
      if (path == '/api/auth/login') {
        return http.Response(
          jsonEncode({'sessionId': 's', 'session': user(0)}),
          200,
        );
      }
      if (path == '/api/auth/switch-role') {
        final Map<String, dynamic> body =
            jsonDecode(request.body) as Map<String, dynamic>;
        switched.add('${body['userRoleId']}');
        return http.Response(jsonEncode(user(1)), 200);
      }
      // The dashboards behind the choice are tested elsewhere.
      return http.Response(
        jsonEncode({'message': 'Not part of this test.'}),
        404,
      );
    });
    await tester.pumpWidget(BiitApp(httpClient: client));
    await signIn(tester, 'right');

    expect(find.text('Choose your role'), findsOneWidget);
    expect(find.text('Access the HOD Dashboard.'), findsOneWidget);
    expect(find.text('Access the Teacher Dashboard.'), findsOneWidget);
    expect(switched, isEmpty);

    await tester.tap(find.text('HOD'));
    await tester.pumpAndSettle();
    expect(switched, ['2']);
    expect(find.text('Choose your role'), findsNothing);
  });
}
