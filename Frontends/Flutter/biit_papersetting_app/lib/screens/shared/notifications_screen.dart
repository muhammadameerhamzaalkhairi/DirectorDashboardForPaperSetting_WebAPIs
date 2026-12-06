import 'package:material_ui/material_ui.dart';

import '../../models/app_notification.dart';
import '../../services/api_exception.dart';
import '../../services/auth_service.dart';
import '../../services/notification_service.dart';
import '../../theme/app_dimensions.dart';
import '../../widgets/shared/headers.dart';
import '../../widgets/shared/notification_tile.dart';
import '../../widgets/shared/state_views.dart';

// Opens the notification list above the current screen.
Future<void> openNotifications(NavigatorState navigator, AuthService auth) {
  return navigator.push(
    MaterialPageRoute<void>(
      builder: (BuildContext pageContext) {
        return NotificationsScreen(auth: auth);
      },
    ),
  );
}

// The notifications of the signed-in user, newest first. New ones arrive live
// while this page is open, and the list is read again after a reconnect.
class NotificationsScreen extends StatefulWidget {
  const NotificationsScreen({super.key, required this.auth});

  final AuthService auth;

  @override
  State<NotificationsScreen> createState() {
    return _NotificationsScreenState();
  }
}

class _NotificationsScreenState extends State<NotificationsScreen> {
  late final NotificationService _service;
  bool _loading = true;
  String? _error;
  List<AppNotification> _items = [];

  @override
  void initState() {
    super.initState();
    _service = NotificationService(client: widget.auth.client);
    widget.auth.live.addReceivedListener(_onLive);
    widget.auth.live.addReconnectedListener(_load);
    _load();
  }

  @override
  void dispose() {
    widget.auth.live.removeReceivedListener(_onLive);
    widget.auth.live.removeReconnectedListener(_load);
    super.dispose();
  }

  Future<void> _load() async {
    try {
      final List<AppNotification> items = await _service.list();
      if (mounted) {
        setState(() {
          _items = items;
          _loading = false;
          _error = null;
        });
      }
    } on ApiException catch (error) {
      if (mounted) {
        setState(() {
          _error = error.message;
          _loading = false;
        });
      }
    }
  }

  // A pushed notification goes to the top without asking the server again.
  void _onLive(AppNotification item) {
    if (!mounted) {
      return;
    }
    setState(() {
      _items.insert(0, item);
    });
  }

  Future<void> _open(AppNotification item) async {
    if (item.read) {
      return;
    }
    try {
      await _service.markRead(item.notificationId);
      if (mounted) {
        setState(() {
          item.read = true;
        });
      }
    } on ApiException catch (error) {
      if (mounted) {
        ScaffoldMessenger.of(context)
            .showSnackBar(SnackBar(content: Text(error.message)));
      }
    }
  }

  Future<void> _readAll() async {
    try {
      await _service.markAllRead();
      await _load();
    } on ApiException catch (error) {
      if (mounted) {
        ScaffoldMessenger.of(context)
            .showSnackBar(SnackBar(content: Text(error.message)));
      }
    }
  }

  bool get _hasUnread {
    for (final AppNotification item in _items) {
      if (!item.read) {
        return true;
      }
    }
    return false;
  }

  Widget _body() {
    final String? failure = _error;
    if (failure != null && _items.isEmpty) {
      return ErrorState(message: failure, onRetry: _load);
    }
    if (_loading) {
      return const LoadingView();
    }
    if (_items.isEmpty) {
      return const EmptyState(
        icon: Icons.notifications_none,
        title: 'No notifications',
        message: 'New comments, decisions and reminders appear here.',
      );
    }
    // Groups follow the list order, which is newest first.
    final List<Widget> rows = [];
    String? lastGroup;
    for (final AppNotification item in _items) {
      if (item.group != lastGroup) {
        rows.add(NotificationGroupHeading(label: item.group));
        lastGroup = item.group;
      }
      rows.add(
        NotificationTile(
          title: item.title,
          message: item.message,
          timeLabel: item.timeLabel,
          unread: !item.read,
          onTap: () {
            _open(item);
          },
        ),
      );
    }
    return ListView(
      padding: const EdgeInsets.all(AppSpacing.screen),
      children: rows,
    );
  }

  @override
  Widget build(BuildContext context) {
    final List<Widget> actions = [];
    if (_hasUnread) {
      actions.add(
        TextButton(onPressed: _readAll, child: const Text('Mark all read')),
      );
    }
    return Scaffold(
      body: SafeArea(
        child: Column(
          children: [
            ScreenHeader(
              title: 'Notifications',
              actions: actions,
              onBack: () {
                Navigator.pop(context);
              },
            ),
            Expanded(child: _body()),
          ],
        ),
      ),
    );
  }
}
