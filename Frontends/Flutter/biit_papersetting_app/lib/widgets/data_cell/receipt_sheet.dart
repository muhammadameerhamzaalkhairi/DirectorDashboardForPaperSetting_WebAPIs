import 'package:material_ui/material_ui.dart';

import '../../theme/app_dimensions.dart';
import '../shared/app_banner.dart';
import '../shared/app_button.dart';
import '../shared/app_dropdown.dart';
import '../shared/app_text_field.dart';
import '../shared/bottom_sheet_frame.dart';
import '../shared/result_dialog.dart';

// Sends the receipt. It returns null when it worked, or a message.
typedef ReceiptAction = Future<String?> Function(
  int? deliveredByUserId,
  String remarks,
);

// Who delivered the sealed packet and optional remarks. The setter is chosen
// first, as the server does when nobody else is named. Closes with true after
// the receipt was recorded.
//
// Used in: Data Cell home, "Submit" on an approved paper.
class ReceiptSheet extends StatefulWidget {
  const ReceiptSheet({
    super.key,
    required this.courseLine,
    required this.examLine,
    required this.setterUserId,
    required this.people,
    required this.onConfirm,
  });

  final String courseLine;
  final String examLine;
  // Chosen at first; null when the paper has no setter.
  final int? setterUserId;
  final List<DropdownOption<int>> people;
  final ReceiptAction onConfirm;

  @override
  State<ReceiptSheet> createState() {
    return _ReceiptSheetState();
  }
}

class _ReceiptSheetState extends State<ReceiptSheet> {
  final TextEditingController _remarks = TextEditingController();
  int? _deliveredBy;
  bool _busy = false;
  String? _error;

  @override
  void initState() {
    super.initState();
    _deliveredBy = widget.setterUserId;
  }

  @override
  void dispose() {
    _remarks.dispose();
    super.dispose();
  }

  Future<void> _confirm() async {
    if (_deliveredBy == null) {
      setState(() {
        _error = 'Choose who delivered the sealed packet.';
      });
      return;
    }
    setState(() {
      _busy = true;
      _error = null;
    });
    final String? failure = await widget.onConfirm(
      _deliveredBy,
      _remarks.text.trim(),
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
    final List<Widget> children = [
      SummaryList(
        rows: [
          SummaryRow('Course', widget.courseLine),
          SummaryRow('Exam', widget.examLine),
        ],
      ),
      const SizedBox(height: AppSpacing.lg),
      AppDropdown<int>(
        label: 'Delivered by',
        options: widget.people,
        value: _deliveredBy,
        onChanged: (int? value) {
          setState(() {
            _deliveredBy = value;
          });
        },
      ),
      const SizedBox(height: AppSpacing.lg),
      AppTextField(
        label: 'Remarks (optional)',
        hint: 'For example: packet sealed and signed',
        controller: _remarks,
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
      title: 'Receive Sealed Packet',
      subtitle: 'Recording this cannot be undone.',
      closeAsIcon: true,
      footer: AppButton(
        label: 'Confirm Receipt',
        expand: true,
        busy: _busy,
        onPressed: _confirm,
      ),
      children: children,
    );
  }
}
