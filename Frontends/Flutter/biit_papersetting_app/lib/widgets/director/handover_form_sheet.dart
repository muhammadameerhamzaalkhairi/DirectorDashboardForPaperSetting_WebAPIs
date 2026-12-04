import 'package:material_ui/material_ui.dart';

import '../../theme/app_dimensions.dart';
import '../shared/app_banner.dart';
import '../shared/app_button.dart';
import '../shared/app_dropdown.dart';
import '../shared/app_text_field.dart';
import '../shared/bottom_sheet_frame.dart';
import '../shared/date_field.dart';

// Sends the new handover. It returns null when it worked, or a message.
typedef HandoverAction = Future<String?> Function(
  int replacementId,
  DateTime start,
  DateTime end,
  String reason,
);

// Replacement, start date, end date and optional reason. The end date may not
// be before the start date. Closes with true after a successful save.
//
// Used in: Director "Role Handover".
class HandoverFormSheet extends StatefulWidget {
  const HandoverFormSheet({
    super.key,
    required this.replacements,
    required this.onConfirm,
    required this.today,
  });

  final List<DropdownOption<int>> replacements;
  final HandoverAction onConfirm;
  // Earliest allowed date.
  final DateTime today;

  @override
  State<HandoverFormSheet> createState() {
    return _HandoverFormSheetState();
  }
}

class _HandoverFormSheetState extends State<HandoverFormSheet> {
  final TextEditingController _reason = TextEditingController();
  int? _replacementId;
  DateTime? _start;
  DateTime? _end;
  bool _busy = false;
  String? _error;

  @override
  void dispose() {
    _reason.dispose();
    super.dispose();
  }

  Future<void> _confirm() async {
    final int? replacement = _replacementId;
    final DateTime? start = _start;
    final DateTime? end = _end;
    // 1. Check the inputs.
    String? problem;
    if (replacement == null || start == null || end == null) {
      problem = 'Choose a replacement, a start date and an end date.';
    } else if (end.isBefore(start)) {
      problem = 'The end date cannot be before the start date.';
    }
    if (problem != null) {
      setState(() {
        _error = problem;
      });
      return;
    }
    // 2. Send.
    setState(() {
      _busy = true;
      _error = null;
    });
    final String? failure = await widget.onConfirm(
      replacement!,
      start!,
      end!,
      _reason.text.trim(),
    );
    if (!mounted) {
      return;
    }
    if (failure == null) {
      Navigator.pop(context, true);
    } else {
      setState(() {
        _busy = false;
        _error = failure;
      });
    }
  }

  @override
  Widget build(BuildContext context) {
    final DateTime lastDate = widget.today.add(const Duration(days: 365));
    final List<Widget> children = [
      AppDropdown<int>(
        label: 'Authorized Replacement',
        options: widget.replacements,
        value: _replacementId,
        onChanged: (int? value) {
          setState(() {
            _replacementId = value;
          });
        },
      ),
      const SizedBox(height: AppSpacing.lg),
      Row(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Expanded(
            child: DateField(
              label: 'Period Start',
              value: _start,
              firstDate: widget.today,
              lastDate: lastDate,
              onChanged: (DateTime date) {
                setState(() {
                  _start = date;
                });
              },
            ),
          ),
          const SizedBox(width: AppSpacing.md),
          Expanded(
            child: DateField(
              label: 'Period End',
              value: _end,
              firstDate: widget.today,
              lastDate: lastDate,
              onChanged: (DateTime date) {
                setState(() {
                  _end = date;
                });
              },
            ),
          ),
        ],
      ),
      const SizedBox(height: AppSpacing.lg),
      AppTextField(
        label: 'Reason (optional)',
        hint: 'For example: official leave',
        controller: _reason,
        lines: 3,
        enabled: !_busy,
      ),
    ];
    final String? problem = _error;
    if (problem != null) {
      children.add(const SizedBox(height: AppSpacing.md));
      children.add(AppBanner(message: problem, tone: BannerTone.error));
    }
    return BottomSheetFrame(
      title: 'Role Handover',
      closeAsIcon: true,
      footer: AppButton(
        label: 'Confirm Handover',
        expand: true,
        busy: _busy,
        onPressed: _confirm,
      ),
      children: children,
    );
  }
}
