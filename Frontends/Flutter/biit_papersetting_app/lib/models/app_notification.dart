// One notification of the signed-in user, from the list or pushed live.
class AppNotification {
  AppNotification({
    required this.notificationId,
    required this.eventType,
    required this.message,
    required this.createdAt,
    required this.read,
    required this.popup,
    this.paperId,
  });

  final int notificationId;
  // For example NEW_COMMENT, APPROVED, CHANGES_REQUESTED, DUE_REMINDER.
  final String eventType;
  final String message;
  final DateTime createdAt;
  bool read;
  // True when the server wants an on-screen popup (new comments).
  final bool popup;
  final int? paperId;

  // The heading of the notification, from its kind.
  String get title {
    switch (eventType) {
      case 'NEW_COMMENT':
        return 'New comment';
      case 'APPROVED':
        return 'Paper approved';
      case 'CHANGES_REQUESTED':
        return 'Changes requested';
      case 'DUE_REMINDER':
        return 'Deadline reminder';
      case 'SETTER_REMINDER':
        return 'Reminder';
      case 'DEADLINE_EXTENDED':
        return 'Deadline extended';
      case 'PAPER_ASSIGNED':
        return 'Paper assigned';
      case 'QUESTION_ASSIGNED':
        return 'Question assigned';
      default:
        return 'Notification';
    }
  }

  // "Today", "Yesterday" or "Earlier": the group on the list.
  String get group {
    final DateTime now = DateTime.now();
    final DateTime today = DateTime(now.year, now.month, now.day);
    final DateTime day = DateTime(
      createdAt.year,
      createdAt.month,
      createdAt.day,
    );
    final int days = today.difference(day).inDays;
    if (days <= 0) {
      return 'Today';
    }
    if (days == 1) {
      return 'Yesterday';
    }
    return 'Earlier';
  }

  // "10:30" for today, otherwise "6 Dec".
  String get timeLabel {
    if (group == 'Today') {
      final String hour = createdAt.hour.toString().padLeft(2, '0');
      final String minute = createdAt.minute.toString().padLeft(2, '0');
      return '$hour:$minute';
    }
    const List<String> months = [
      'Jan',
      'Feb',
      'Mar',
      'Apr',
      'May',
      'Jun',
      'Jul',
      'Aug',
      'Sep',
      'Oct',
      'Nov',
      'Dec',
    ];
    return '${createdAt.day} ${months[createdAt.month - 1]}';
  }

  factory AppNotification.fromJson(Map<String, dynamic> json) {
    return AppNotification(
      notificationId: json['notificationId'] as int,
      eventType: json['eventType'] as String,
      message: json['message'] as String,
      createdAt: DateTime.parse(json['createdAtUtc'] as String).toLocal(),
      read: json['readAtUtc'] != null,
      popup: json['popup'] as bool? ?? false,
      paperId: json['paperId'] as int?,
    );
  }
}
