import 'package:material_ui/material_ui.dart';

import '../../models/review.dart';
import '../../services/api_exception.dart';
import '../../services/auth_service.dart';
import '../../services/delegation_service.dart';
import '../../theme/app_dimensions.dart';
import '../../widgets/director/handover_form_sheet.dart';
import '../../widgets/director/handover_widgets.dart';
import '../../widgets/shared/app_dropdown.dart';
import '../../widgets/shared/app_snack_bar.dart';
import '../../widgets/shared/bottom_sheet_frame.dart';
import '../../widgets/shared/confirm_dialog.dart';
import '../../widgets/shared/headers.dart';
import '../../widgets/shared/state_views.dart';
import '../../widgets/shared/status_badge.dart';

// "Role Handover": the Director lets a faculty member act as Director for a
// period, and can end it early.
class RoleHandoverScreen extends StatefulWidget {
  const RoleHandoverScreen({super.key, required this.auth});

  final AuthService auth;

  @override
  State<RoleHandoverScreen> createState() {
    return _RoleHandoverScreenState();
  }
}

class _RoleHandoverScreenState extends State<RoleHandoverScreen> {
  late final DelegationService _delegations;

  bool _loading = true;
  String? _error;
  List<Delegation> _all = [];

  @override
  void initState() {
    super.initState();
    _delegations = DelegationService(client: widget.auth.client);
    _load();
  }

  Future<void> _load() async {
    setState(() {
      _loading = true;
      _error = null;
    });
    try {
      final List<Delegation> all = await _delegations.list();
      if (mounted) {
        setState(() {
          _all = all;
          _loading = false;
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

  // The handover that is running or about to start.
  Delegation? get _current {
    for (final Delegation delegation in _all) {
      if (delegation.status == 'ACTIVE' || delegation.status == 'SCHEDULED') {
        return delegation;
      }
    }
    return null;
  }

  // "2026-12-20 09:00" as "20 Dec 2026".
  String _date(String local) {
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
    final List<String> parts = local.substring(0, 10).split('-');
    final int month = int.parse(parts[1]);
    final int day = int.parse(parts[2]);
    return '$day ${months[month - 1]} ${parts[0]}';
  }

  Future<void> _start() async {
    List<StaffMember> staff;
    try {
      staff = await _delegations.staff();
    } on ApiException catch (error) {
      if (mounted) {
        showAppSnackBar(context, error.message, isError: true);
      }
      return;
    }
    if (!mounted) {
      return;
    }
    final int? myId = widget.auth.session.info?.userId;
    final List<DropdownOption<int>> options = [];
    for (final StaffMember person in staff) {
      if (person.isFaculty && person.userId != myId) {
        options.add(DropdownOption<int>(person.userId, person.fullName));
      }
    }
    final DateTime now = DateTime.now();
    final bool? saved = await showAppSheet<bool>(
      context,
      HandoverFormSheet(
        replacements: options,
        today: DateTime(now.year, now.month, now.day),
        onConfirm:
            (
              int replacementId,
              DateTime start,
              DateTime end,
              String reason,
            ) async {
              try {
                await _delegations.grant(replacementId, start, end, reason);
                return null;
              } on ApiException catch (error) {
                return error.message;
              }
            },
      ),
    );
    if (saved == true && mounted) {
      showAppSnackBar(context, 'The handover was saved.');
      await _load();
    }
  }

  Future<void> _end(Delegation delegation) async {
    final bool done = await showConfirmDialog(
      context,
      ConfirmDialog(
        title: 'End the handover?',
        message:
            '${delegation.delegateName} will lose Director authority '
            'immediately. The handover stays in the history.',
        confirmLabel: 'End Handover',
        destructive: true,
        onConfirm: (String comment) async {
          try {
            await _delegations.revoke(delegation.delegationId);
            return null;
          } on ApiException catch (error) {
            return error.message;
          }
        },
      ),
    );
    if (done && mounted) {
      showAppSnackBar(context, 'The handover was ended.');
      await _load();
    }
  }

  Widget _body() {
    final String? failure = _error;
    if (failure != null) {
      return ErrorState(message: failure, onRetry: _load);
    }
    if (_loading) {
      return const LoadingView();
    }
    final List<Widget> list = [];
    final Delegation? current = _current;
    if (current == null) {
      list.add(NoHandoverCard(onStart: _start));
    } else {
      String until = 'Until ${_date(current.endsAtLocal)}';
      if (current.status == 'SCHEDULED') {
        until =
            'From ${_date(current.startsAtLocal)} until '
            '${_date(current.endsAtLocal)}';
      }
      list.add(
        ActiveHandoverCard(
          replacementName: current.delegateName,
          untilLabel: until,
          onEnd: () {
            _end(current);
          },
        ),
      );
    }
    list.add(const SizedBox(height: AppSpacing.screen));
    list.add(const Text('Previous Handovers'));
    list.add(const SizedBox(height: AppSpacing.md));
    int shown = 0;
    for (final Delegation delegation in _all) {
      if (delegation.status == 'ACTIVE' || delegation.status == 'SCHEDULED') {
        continue;
      }
      String label = 'Completed';
      StatusTone tone = StatusTone.success;
      if (delegation.status == 'REVOKED') {
        label = 'Ended early';
        tone = StatusTone.neutral;
      }
      list.add(
        HandoverHistoryRow(
          name: delegation.delegateName,
          periodLabel:
              '${_date(delegation.startsAtLocal)} - '
              '${_date(delegation.endsAtLocal)}',
          statusLabel: label,
          statusTone: tone,
        ),
      );
      shown = shown + 1;
    }
    if (shown == 0) {
      list.add(
        const EmptyState(
          title: 'No earlier handovers',
          message: 'Finished handovers appear here.',
        ),
      );
    }
    return ListView(
      padding: const EdgeInsets.all(AppSpacing.screen),
      children: list,
    );
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      body: SafeArea(
        child: Column(
          children: [
            ScreenHeader(
              title: 'Role Handover',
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
