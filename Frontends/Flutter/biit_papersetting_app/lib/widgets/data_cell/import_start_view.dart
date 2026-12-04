import 'package:material_ui/material_ui.dart';

import '../../theme/app_dimensions.dart';
import '../shared/app_button.dart';
import '../shared/segment_tabs.dart';
import 'import_widgets.dart';

// Step 1 of the import: the three steps, the choice between academic data and
// a datesheet, the upload area and "Continue".
// "Continue" stays disabled until a file has been chosen (onContinue is null).
//
// Used in: the Data Cell Import tab.
class ImportStartView extends StatelessWidget {
  const ImportStartView({
    super.key,
    required this.onChooseFile,
    required this.kinds,
    required this.kindIndex,
    required this.onKindSelected,
    this.onContinue,
    this.fileName,
    this.uploading = false,
    this.errorMessage,
  });

  final VoidCallback onChooseFile;
  // The two kinds of files and the chosen one.
  final List<String> kinds;
  final int kindIndex;
  final ValueChanged<int> onKindSelected;
  final VoidCallback? onContinue;
  final String? fileName;
  final bool uploading;
  final String? errorMessage;

  @override
  Widget build(BuildContext context) {
    return Padding(
      padding: const EdgeInsets.all(AppSpacing.screen),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          // Scrolls when the window is short; "Continue" stays at the bottom.
          Expanded(
            child: SingleChildScrollView(
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: [
                  const ImportStepper(currentStep: 0),
                  const SizedBox(height: AppSpacing.lg),
                  FilledToggle(
                    labels: kinds,
                    selectedIndex: kindIndex,
                    onSelected: onKindSelected,
                  ),
                  const SizedBox(height: AppSpacing.lg),
                  UploadDropZone(
                    onTap: onChooseFile,
                    fileName: fileName,
                    uploading: uploading,
                    errorMessage: errorMessage,
                  ),
                ],
              ),
            ),
          ),
          const SizedBox(height: AppSpacing.md),
          AppButton(
            label: 'Continue',
            expand: true,
            busy: uploading,
            onPressed: onContinue,
          ),
        ],
      ),
    );
  }
}
