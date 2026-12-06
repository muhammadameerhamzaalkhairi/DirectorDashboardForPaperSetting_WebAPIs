import '../models/review.dart';
import 'api_client.dart';

// Role handover: the Director gives temporary Acting Director authority.
class DelegationService {
  DelegationService({required this.client});

  final ApiClient client;

  // The Director sees every handover; anyone else sees those given to them.
  Future<List<Delegation>> list() async {
    final List<dynamic> items = await client.getList('/api/delegations');
    final List<Delegation> delegations = [];
    for (final dynamic item in items) {
      delegations.add(Delegation.fromJson(item as Map<String, dynamic>));
    }
    return delegations;
  }

  // The handover that gives the signed-in user Director authority now.
  Future<Delegation?> activeForMe() async {
    for (final Delegation delegation in await list()) {
      if (delegation.status == 'ACTIVE') {
        return delegation;
      }
    }
    return null;
  }

  // Staff who can receive a handover (Director only).
  Future<List<StaffMember>> staff() async {
    final List<dynamic> items = await client.getList('/api/staff');
    final List<StaffMember> staff = [];
    for (final dynamic item in items) {
      staff.add(StaffMember.fromJson(item as Map<String, dynamic>));
    }
    return staff;
  }

  // Times are sent with the Pakistan offset (+05:00).
  Future<void> grant(
    int userId,
    DateTime start,
    DateTime end,
    String reason,
  ) async {
    await client.post(
      '/api/director/delegations',
      body: {
        'delegateUserId': userId,
        'startsAt': '${_day(start)}T00:00:00+05:00',
        'endsAt': '${_day(end)}T23:59:00+05:00',
        'reason': reason,
      },
    );
  }

  Future<void> revoke(int delegationId) async {
    await client.delete('/api/director/delegations/$delegationId');
  }

  // "2026-12-20".
  String _day(DateTime date) {
    final String month = date.month.toString().padLeft(2, '0');
    final String day = date.day.toString().padLeft(2, '0');
    return '${date.year}-$month-$day';
  }
}
