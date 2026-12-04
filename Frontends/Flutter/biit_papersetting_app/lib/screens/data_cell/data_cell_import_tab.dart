import 'dart:typed_data';

import 'package:file_picker/file_picker.dart';
import 'package:material_ui/material_ui.dart';

import '../../models/datesheet_preview.dart';
import '../../models/workbook_preview.dart';
import '../../services/academic_import_service.dart';
import '../../services/api_exception.dart';
import '../../services/auth_service.dart';
import '../../services/datesheet_service.dart';
import '../../widgets/data_cell/import_start_view.dart';
import '../../widgets/shared/headers.dart';
import 'datesheet_preview_screen.dart';
import 'workbook_preview_screen.dart';

// The Import tab, first step: choose the academic workbook or a datesheet and
// upload it for a preview. Nothing is saved to the database here.
class DataCellImportTab extends StatefulWidget {
  const DataCellImportTab({
    super.key,
    required this.auth,
    required this.onBack,
  });

  final AuthService auth;
  // Returns to the Home tab.
  final VoidCallback onBack;

  @override
  State<DataCellImportTab> createState() {
    return _DataCellImportTabState();
  }
}

class _DataCellImportTabState extends State<DataCellImportTab> {
  // Positions in the switch above the upload area.
  static const int _academic = 0;
  static const int _datesheet = 1;

  late final AcademicImportService _imports;
  late final DatesheetService _datesheets;

  int _kind = _academic;

  String? _fileName;
  Uint8List? _bytes;
  bool _uploading = false;
  String? _error;

  @override
  void initState() {
    super.initState();
    _imports = AcademicImportService(client: widget.auth.client);
    _datesheets = DatesheetService(client: widget.auth.client);
  }

  void _selectKind(int kind) {
    if (_uploading || kind == _kind) {
      return;
    }
    // A file chosen for the other kind must not be sent by mistake.
    setState(() {
      _kind = kind;
      _fileName = null;
      _bytes = null;
      _error = null;
    });
  }

  Future<void> _chooseFile() async {
    if (_uploading) {
      return;
    }
    final PlatformFile? file = await FilePicker.pickFile(
      type: FileType.custom,
      allowedExtensions: ['xlsx'],
    );
    // Cancelled: keep what was chosen before.
    if (file == null || !mounted) {
      return;
    }
    final Uint8List bytes = await file.readAsBytes();
    if (!mounted) {
      return;
    }
    int limit = AcademicImportService.maxFileBytes;
    String tooLarge = 'The workbook is larger than 10 MB.';
    if (_kind == _datesheet) {
      limit = DatesheetService.maxFileBytes;
      tooLarge = 'The datesheet is larger than 5 MB.';
    }
    String? problem;
    if (!file.name.toLowerCase().endsWith('.xlsx')) {
      problem = 'Choose an Excel workbook saved as .xlsx.';
    } else if (bytes.isEmpty) {
      problem = 'The chosen file is empty.';
    } else if (bytes.length > limit) {
      problem = tooLarge;
    }
    setState(() {
      _error = problem;
      if (problem == null) {
        _fileName = file.name;
        _bytes = bytes;
      } else {
        _fileName = null;
        _bytes = null;
      }
    });
  }

  Future<void> _upload() async {
    final String? name = _fileName;
    final Uint8List? bytes = _bytes;
    if (_uploading || name == null || bytes == null) {
      return;
    }
    setState(() {
      _uploading = true;
      _error = null;
    });
    try {
      Widget page;
      if (_kind == _datesheet) {
        final DatesheetPreview preview = await _datesheets.upload(name, bytes);
        page = DatesheetPreviewScreen(service: _datesheets, preview: preview);
      } else {
        final WorkbookPreview preview = await _imports.upload(name, bytes);
        page = WorkbookPreviewScreen(service: _imports, preview: preview);
      }
      if (!mounted) {
        return;
      }
      setState(() {
        _uploading = false;
      });
      await _openPreview(page);
    } on ApiException catch (error) {
      if (!mounted) {
        return;
      }
      setState(() {
        _uploading = false;
        _error = error.message;
      });
    }
  }

  Future<void> _openPreview(Widget page) async {
    final bool? imported = await Navigator.of(context).push(
      MaterialPageRoute<bool>(
        builder: (BuildContext pageContext) {
          return page;
        },
      ),
    );
    // Back from the preview: start again with an empty upload area.
    if (mounted) {
      setState(() {
        _fileName = null;
        _bytes = null;
      });
      // A finished import returns to Home, which loads the new data.
      if (imported == true) {
        widget.onBack();
      }
    }
  }

  @override
  Widget build(BuildContext context) {
    VoidCallback? next;
    if (_bytes != null) {
      next = _upload;
    }
    return Column(
      children: [
        ScreenHeader(
          title: 'Import Academic Data',
          highlight: true,
          onBack: widget.onBack,
        ),
        Expanded(
          child: ImportStartView(
            kinds: const ['Academic Data', 'Date Sheet'],
            kindIndex: _kind,
            onKindSelected: _selectKind,
            fileName: _fileName,
            uploading: _uploading,
            errorMessage: _error,
            onChooseFile: _chooseFile,
            onContinue: next,
          ),
        ),
      ],
    );
  }
}
