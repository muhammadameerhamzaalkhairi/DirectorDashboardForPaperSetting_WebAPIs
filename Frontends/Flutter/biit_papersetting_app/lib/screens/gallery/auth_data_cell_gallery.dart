import 'package:material_ui/material_ui.dart';

import '../../widgets/auth/login_form.dart';
import '../../widgets/data_cell/datesheet_summary_card.dart';
import '../../widgets/data_cell/import_widgets.dart';
import '../../widgets/data_cell/preview_table.dart';
import '../../widgets/data_cell/row_edit_dialog.dart';
import '../../widgets/data_cell/session_settings_dialog.dart';
import '../../widgets/shared/app_button.dart';
import '../../widgets/shared/gallery_layout.dart';
import '../../widgets/shared/result_dialog.dart';
import 'gallery_sample_data.dart';

// Gallery part for the login form.
class AuthGallery extends StatefulWidget {
  const AuthGallery({super.key});

  @override
  State<AuthGallery> createState() {
    return _AuthGalleryState();
  }
}

class _AuthGalleryState extends State<AuthGallery> {
  final TextEditingController _email = TextEditingController();
  final TextEditingController _password = TextEditingController();
  bool _busy = false;
  String? _error;

  @override
  void dispose() {
    _email.dispose();
    _password.dispose();
    super.dispose();
  }

  // Shows the busy state and then the wrong-credentials message.
  Future<void> _signIn() async {
    setState(() {
      _busy = true;
      _error = null;
    });
    await Future<void>.delayed(const Duration(milliseconds: 1200));
    if (!mounted) {
      return;
    }
    setState(() {
      _busy = false;
      _error = 'Sample only: wrong email or password.';
    });
  }

  @override
  Widget build(BuildContext context) {
    return GallerySection(
      title: 'Login',
      items: [
        GalleryItem(
          label: 'A1. Login form (tap Sign in empty, then with sample text)',
          children: [
            LoginForm(
              emailController: _email,
              passwordController: _password,
              busy: _busy,
              errorMessage: _error,
              onSubmit: _signIn,
            ),
          ],
        ),
      ],
    );
  }
}

// Gallery part for the Data Cell widgets.
class DataCellGallery extends StatefulWidget {
  const DataCellGallery({super.key});

  @override
  State<DataCellGallery> createState() {
    return _DataCellGalleryState();
  }
}

class _DataCellGalleryState extends State<DataCellGallery> {
  int _step = 0;
  String? _fileName;

  void _openRowEditor() {
    showDialog<bool>(
      context: context,
      barrierDismissible: false,
      builder: (BuildContext dialogContext) {
        return RowEditDialog(
          title: 'Edit row 2',
          values: const {
            'Name': '',
            'Email': 'student@example.com',
            'Role': 'Teacher',
          },
          onSave: (Map<String, String> values) async {
            if (values['Name'] == '') {
              return 'Name is required.';
            }
            return fakeSuccess();
          },
        );
      },
    );
  }

  // canSave shows the dialog with and without session saving.
  void _openSessionSettings(bool canSave) {
    SessionSaveAction? save;
    if (canSave) {
      save = (int year, String season) {
        return fakeSuccess();
      };
    }
    showDialog<bool>(
      context: context,
      builder: (BuildContext dialogContext) {
        return SessionSettingsDialog(
          currentSession: 'Fall 2026',
          years: const [2026, 2027],
          seasons: const ['Spring', 'Summer', 'Fall'],
          onSave: save,
        );
      },
    );
  }

  void _openImportResult() {
    showDialog<void>(
      context: context,
      builder: (BuildContext dialogContext) {
        return ResultDialog(
          title: 'Import Successful!',
          summaryTitle: 'Import Summary',
          rows: const [
            SummaryRow('Users', '24'),
            SummaryRow('Courses', '8'),
            SummaryRow('Enrollments', '120'),
          ],
          primaryLabel: 'Done',
          onPrimary: () {
            Navigator.pop(dialogContext);
          },
        );
      },
    );
  }

  @override
  Widget build(BuildContext context) {
    return GallerySection(
      title: 'Data Cell',
      items: [
        GalleryItem(
          label: 'D1. Import steps (tap the button to move)',
          children: [
            ImportStepper(currentStep: _step),
            AppButton(
              label: 'Next step',
              variant: AppButtonVariant.light,
              size: AppButtonSize.small,
              onPressed: () {
                setState(() {
                  _step = (_step + 1) % 3;
                });
              },
            ),
          ],
        ),
        GalleryItem(
          label: 'D2. Upload box (tap), uploading, and rejected file',
          children: [
            UploadDropZone(
              fileName: _fileName,
              onTap: () {
                setState(() {
                  _fileName = 'sample-bulk-data.xlsx';
                });
              },
            ),
            UploadDropZone(
              fileName: 'sample-bulk-data.xlsx',
              uploading: true,
              onTap: () {},
            ),
            UploadDropZone(
              errorMessage: 'Only .xlsx files can be uploaded.',
              onTap: () {},
            ),
          ],
        ),
        GalleryItem(
          label: 'D3. Preview table (scrolls sideways) and empty sheet',
          children: [
            const FileNameRow(
              fileName: 'sample-bulk-data.xlsx',
              rowCountLabel: '2 rows found',
            ),
            PreviewTable(
              columns: const ['Name', 'Email', 'Role', 'Department'],
              rows: const [
                PreviewRow([
                  sampleTeacher,
                  'ayesha@example.com',
                  'Teacher',
                  'CS',
                ]),
                PreviewRow([
                  '',
                  'student@example.com',
                  'Teacher',
                  'CS',
                ], problem: 'Name is required.'),
              ],
              onEdit: (int index) {
                _openRowEditor();
              },
              onDelete: (int index) {
                saySample(context, 'delete row');
              },
            ),
            const PreviewTable(columns: ['Name'], rows: []),
          ],
        ),
        GalleryItem(
          label: 'D4. Datesheet summary: ready, and with problems',
          children: [
            DatesheetSummaryCard(
              fields: const [
                SummaryRow('Session', 'Fall 2026'),
                SummaryRow('Exam type', 'Final Term'),
                SummaryRow('First exam', '12 Jan 2027'),
                SummaryRow('Submission due', '5 Jan 2027'),
              ],
              canConfirm: true,
              onConfirm: () {
                saySample(context, 'confirm datesheet');
              },
            ),
            DatesheetSummaryCard(
              fields: const [SummaryRow('Session', 'Fall 2026')],
              canConfirm: false,
              errors: const ['The first exam date is missing.'],
              warnings: const ['Two courses share one time slot.'],
              onConfirm: () {},
            ),
          ],
        ),
        GalleryItem(
          label: 'D5. Open: Data Cell dialogs',
          children: [
            _open('Edit row (save empty name to see error)', _openRowEditor),
            _open('Session settings', () {
              _openSessionSettings(true);
            }),
            _open('Session settings: saving not supported', () {
              _openSessionSettings(false);
            }),
            _open('Import successful', _openImportResult),
          ],
        ),
      ],
    );
  }

  Widget _open(String label, VoidCallback onPressed) {
    return AppButton(
      label: label,
      variant: AppButtonVariant.outline,
      size: AppButtonSize.medium,
      expand: true,
      onPressed: onPressed,
    );
  }
}
