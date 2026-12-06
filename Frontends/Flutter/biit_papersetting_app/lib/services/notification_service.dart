import '../models/app_notification.dart';
import 'api_client.dart';

// The notification list of the signed-in user.
class NotificationService {
  NotificationService({required this.client});

  final ApiClient client;

  // GET /api/notifications: newest first.
  Future<List<AppNotification>> list() async {
    final Map<String, dynamic> data = await client.get('/api/notifications');
    final List<AppNotification> items = [];
    for (final dynamic item in data['items'] as List<dynamic>) {
      items.add(AppNotification.fromJson(item as Map<String, dynamic>));
    }
    return items;
  }

  // POST /api/notifications/{id}/read
  Future<void> markRead(int notificationId) async {
    await client.post('/api/notifications/$notificationId/read');
  }

  // POST /api/notifications/read-all
  Future<void> markAllRead() async {
    await client.post('/api/notifications/read-all');
  }
}
