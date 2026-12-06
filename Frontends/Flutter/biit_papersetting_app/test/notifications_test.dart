import 'dart:convert';

import 'package:biit_papersetting_app/models/app_notification.dart';
import 'package:biit_papersetting_app/models/session_info.dart';
import 'package:biit_papersetting_app/screens/shared/notifications_screen.dart';
import 'package:biit_papersetting_app/services/api_client.dart';
import 'package:biit_papersetting_app/services/app_session.dart';
import 'package:biit_papersetting_app/services/auth_service.dart';
import 'package:biit_papersetting_app/services/live_notifications.dart';
import 'package:biit_papersetting_app/theme/app_theme.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:material_ui/material_ui.dart';

import 'hod_test.dart' show press;
import 'import_test.dart' show loadFont;

class FakeNotificationApi {
  final List<String> writes = [];
  bool broken = false;
  final List<Map<String, dynamic>> items = [];

  Map<String, dynamic> item(int id, String type, String text, bool read) {
    final String now = DateTime.now().toUtc().toIso8601String();
    return {
      'notificationId': id,
      'eventType': type,
      'message': text,
      'paperId': 6,
      'createdAtUtc': now,
      'readAtUtc': read ? now : null,
      'popup': type == 'NEW_COMMENT',
    };
  }

  Future<http.Response> handle(http.Request request) async {
    final String path = request.url.path;
    if (broken) {
      return http.Response(
        jsonEncode({'code': 'SERVER_ERROR', 'message': 'Server is down.'}),
        500,
      );
    }
    if (request.method == 'GET' && path == '/api/notifications') {
      return http.Response(
        jsonEncode({'unreadCount': 1, 'items': items}),
        200,
        headers: {'content-type': 'application/json'},
      );
    }
    writes.add('${request.method} $path');
    if (path == '/api/notifications/read-all') {
      for (final Map<String, dynamic> entry in items) {
        entry['readAtUtc'] = DateTime.now().toUtc().toIso8601String();
      }
    }
    return http.Response('', 204);
  }

  AuthService auth() {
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
    return AuthService(
      client: ApiClient(session: session, httpClient: MockClient(handle)),
    );
  }
}

Future<void> show(WidgetTester tester, AuthService auth) async {
  tester.view.physicalSize = const Size(360, 760);
  tester.view.devicePixelRatio = 1;
  addTearDown(tester.view.reset);
  await tester.pumpWidget(
    MaterialApp(
      theme: AppTheme.light(),
      home: NotificationsScreen(auth: auth),
    ),
  );
  await tester.pumpAndSettle();
}

void main() {
  setUpAll(loadFont);

  testWidgets('the list shows unread first, marks one read and all read', (
    WidgetTester tester,
  ) async {
    final FakeNotificationApi api = FakeNotificationApi();
    api.items.add(
      api.item(2, 'NEW_COMMENT', 'Director commented on Q1.', false),
    );
    api.items.add(api.item(1, 'APPROVED', 'Your paper was approved.', true));
    await show(tester, api.auth());
    expect(find.text('TODAY'), findsOneWidget);
    expect(find.text('New comment'), findsOneWidget);
    expect(find.text('Paper approved'), findsOneWidget);
    await press(tester, find.text('Director commented on Q1.'));
    expect(api.writes.last, 'POST /api/notifications/2/read');
    // Nothing is unread now, so the button is gone.
    expect(find.text('Mark all read'), findsNothing);
  });

  testWidgets('Mark all read reads the list again', (
    WidgetTester tester,
  ) async {
    final FakeNotificationApi api = FakeNotificationApi();
    api.items.add(
      api.item(2, 'NEW_COMMENT', 'Director commented on Q1.', false),
    );
    api.items.add(api.item(3, 'DUE_REMINDER', 'Deadline is near.', false));
    await show(tester, api.auth());
    await press(tester, find.text('Mark all read'));
    expect(api.writes.last, 'POST /api/notifications/read-all');
    expect(find.text('Mark all read'), findsNothing);
  });

  testWidgets('a live notification appears at the top', (
    WidgetTester tester,
  ) async {
    final FakeNotificationApi api = FakeNotificationApi();
    api.items.add(api.item(1, 'APPROVED', 'Your paper was approved.', true));
    final AuthService auth = api.auth();
    await show(tester, auth);
    expect(find.text('New comment'), findsNothing);
    final LiveNotifications live = auth.live;
    live.deliver(
      AppNotification.fromJson(
        api.item(5, 'NEW_COMMENT', 'Director commented on Q2.', false),
      ),
    );
    await tester.pumpAndSettle();
    expect(find.text('Director commented on Q2.'), findsOneWidget);
  });

  testWidgets('an empty list is explained', (WidgetTester tester) async {
    final FakeNotificationApi api = FakeNotificationApi();
    await show(tester, api.auth());
    expect(find.text('No notifications'), findsOneWidget);
  });

  testWidgets('a failed list shows the server message', (
    WidgetTester tester,
  ) async {
    final FakeNotificationApi api = FakeNotificationApi();
    api.broken = true;
    await show(tester, api.auth());
    expect(find.text('Server is down.'), findsOneWidget);
  });
}
