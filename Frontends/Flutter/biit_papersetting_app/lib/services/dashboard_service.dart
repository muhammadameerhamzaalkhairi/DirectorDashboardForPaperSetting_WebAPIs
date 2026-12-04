import '../models/current_exam.dart';
import '../models/handover_paper.dart';
import 'api_client.dart';

// Read requests used by the home pages.
class DashboardService {
  DashboardService({required this.client});

  final ApiClient client;

  // GET /api/exams/current
  Future<CurrentExam> currentExam() async {
    return CurrentExam.fromJson(await client.get('/api/exams/current'));
  }

  // GET /api/notifications: only the unread number is needed for the bell.
  Future<int> unreadNotifications() async {
    final Map<String, dynamic> data = await client.get('/api/notifications');
    return data['unreadCount'] as int;
  }

  // Data Cell only: approved papers, waiting ones first, then received ones.
  Future<List<HandoverPaper>> handoverPapers() async {
    final List<HandoverPaper> papers = [];
    final List<dynamic> pending = await client.getList(
      '/api/datacell/receipts/pending',
    );
    for (final dynamic item in pending) {
      papers.add(HandoverPaper.fromPendingJson(item as Map<String, dynamic>));
    }
    final List<dynamic> received = await client.getList(
      '/api/datacell/receipts',
    );
    for (final dynamic item in received) {
      papers.add(HandoverPaper.fromReceivedJson(item as Map<String, dynamic>));
    }
    return papers;
  }
}
