import 'dart:typed_data';

import 'package:material_ui/material_ui.dart';

import '../../models/print_export.dart';
import '../../services/api_exception.dart';
import '../../services/auth_service.dart';
import '../../services/print_service.dart';
import '../../widgets/shared/paper_preview_view.dart';

// The approved paper as a PDF made by the server. The PDF is built from the
// exact approved revision the first time it is opened, then read from storage.
// Only the setter, the department's HOD and the Director may open it.
//
// Used in: Director home and Teacher home, "View PDF" on an approved paper.
class ApprovedPdfScreen extends StatefulWidget {
  const ApprovedPdfScreen({
    super.key,
    required this.auth,
    required this.paperId,
    required this.courseCode,
  });

  final AuthService auth;
  final int paperId;
  final String courseCode;

  @override
  State<ApprovedPdfScreen> createState() {
    return _ApprovedPdfScreenState();
  }
}

class _ApprovedPdfScreenState extends State<ApprovedPdfScreen> {
  late final PrintService _print;
  Uint8List? _bytes;
  String? _error;
  String _fileName = 'approved-paper.pdf';

  @override
  void initState() {
    super.initState();
    _print = PrintService(client: widget.auth.client);
    _load();
  }

  Future<void> _load() async {
    setState(() {
      _bytes = null;
      _error = null;
    });
    try {
      final PrintExport export = await _print.latestOrGenerate(widget.paperId);
      final Uint8List bytes = await _print.download(export.exportId);
      if (mounted) {
        setState(() {
          _bytes = bytes;
          _fileName = export.fileName;
        });
      }
    } on ApiException catch (error) {
      if (mounted) {
        setState(() {
          _error = error.message;
        });
      }
    }
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      body: SafeArea(
        child: PaperPreviewView(
          bytes: _bytes,
          fileName: _fileName,
          errorMessage: _error,
          onBack: () {
            Navigator.pop(context);
          },
          onRetry: _load,
        ),
      ),
    );
  }
}
