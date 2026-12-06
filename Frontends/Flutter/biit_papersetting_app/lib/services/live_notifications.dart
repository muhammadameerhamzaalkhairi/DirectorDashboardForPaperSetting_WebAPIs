import 'package:signalr_netcore/signalr_client.dart';

import '../models/app_notification.dart';
import 'api_config.dart';

// Live notifications over SignalR (hub /hubs/notifications). The session id is
// sent as the access token. The connection reconnects by itself; after it
// returns, listeners are told so they can read the list again, because
// anything sent while offline is only in the REST list.
class LiveNotifications {
  LiveNotifications({this.baseUrl = ApiConfig.baseUrl}) : enabled = true;

  // A connection that does nothing, for tests.
  LiveNotifications.off() : baseUrl = '', enabled = false;

  final String baseUrl;
  final bool enabled;

  HubConnection? _connection;
  final List<void Function(AppNotification)> _onReceived = [];
  final List<void Function()> _onReconnected = [];

  // "off", "connecting", "connected", "reconnecting" or "failed".
  String state = 'off';

  void addReceivedListener(void Function(AppNotification) listener) {
    _onReceived.add(listener);
  }

  void removeReceivedListener(void Function(AppNotification) listener) {
    _onReceived.remove(listener);
  }

  void addReconnectedListener(void Function() listener) {
    _onReconnected.add(listener);
  }

  void removeReconnectedListener(void Function() listener) {
    _onReconnected.remove(listener);
  }

  // Hands one notification to every listener. The hub calls this; tests call
  // it to pretend the server pushed one.
  void deliver(AppNotification item) {
    for (final void Function(AppNotification) listener in List.of(
      _onReceived,
    )) {
      listener(item);
    }
  }

  // Opens the connection for this session. A failure is not fatal: the app
  // works from the REST list and the next sign-in tries again.
  Future<void> start(String sessionId) async {
    if (!enabled) {
      return;
    }
    await stop();
    state = 'connecting';
    final HubConnection connection = HubConnectionBuilder()
        .withUrl(
          '$baseUrl/hubs/notifications',
          options: HttpConnectionOptions(
            accessTokenFactory: () {
              return Future<String>.value(sessionId);
            },
          ),
        )
        .withAutomaticReconnect()
        .build();
    connection.on('notificationReceived', (List<Object?>? arguments) {
      if (arguments == null || arguments.isEmpty) {
        return;
      }
      final Object? first = arguments.first;
      if (first is! Map<Object?, Object?>) {
        return;
      }
      deliver(AppNotification.fromJson(Map<String, dynamic>.from(first)));
    });
    connection.onreconnecting(({Exception? error}) {
      state = 'reconnecting';
    });
    connection.onreconnected(({String? connectionId}) {
      state = 'connected';
      for (final void Function() listener in List.of(_onReconnected)) {
        listener();
      }
    });
    connection.onclose(({Exception? error}) {
      state = 'failed';
    });
    _connection = connection;
    try {
      await connection.start();
      state = 'connected';
    } catch (error) {
      state = 'failed';
    }
  }

  Future<void> stop() async {
    final HubConnection? connection = _connection;
    _connection = null;
    state = 'off';
    if (connection != null) {
      try {
        await connection.stop();
      } catch (error) {
        // Already closed.
      }
    }
  }
}
