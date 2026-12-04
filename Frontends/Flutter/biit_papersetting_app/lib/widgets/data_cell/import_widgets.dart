import 'package:material_ui/material_ui.dart';

import '../../theme/app_colors.dart';
import '../../theme/app_dimensions.dart';
import '../../theme/app_typography.dart';
import '../../theme/dashed_border.dart';
import '../shared/app_banner.dart';

// "1. Upload — 2. Preview — 3. Done". currentStep is 0, 1 or 2.
//
// Used in: workbook import and datesheet import.
class ImportStepper extends StatelessWidget {
  const ImportStepper({super.key, required this.currentStep});

  final int currentStep;

  @override
  Widget build(BuildContext context) {
    const List<String> labels = ['1. Upload', '2. Preview', '3. Done'];
    final List<Widget> row = [];
    for (int index = 0; index < labels.length; index++) {
      Color fill = AppColors.surface;
      Color text = AppColors.textSecondary;
      Color outline = AppColors.border;
      if (index == currentStep) {
        fill = AppColors.primary;
        text = AppColors.onPrimary;
        outline = AppColors.primary;
      }
      if (index > 0) {
        // Line connecting two steps.
        row.add(
          const Expanded(
            child: Divider(indent: AppSpacing.xxs, endIndent: AppSpacing.xxs),
          ),
        );
      }
      row.add(
        Container(
          padding: const EdgeInsets.symmetric(
            horizontal: AppSpacing.sm,
            vertical: AppSpacing.xs,
          ),
          decoration: BoxDecoration(
            color: fill,
            borderRadius: BorderRadius.circular(AppRadius.pill),
            border: Border.all(color: outline),
          ),
          child: Text(
            labels[index],
            style: AppTextStyles.chip.copyWith(color: text),
          ),
        ),
      );
    }
    return Row(children: row);
  }
}

// The dashed box that opens the file picker.
// - fileName shows the chosen file.
// - uploading shows progress and blocks taps.
// - errorMessage shows a wrong or rejected file.
//
// Used in: workbook import and datesheet import.
class UploadDropZone extends StatelessWidget {
  const UploadDropZone({
    super.key,
    required this.onTap,
    this.title = 'Upload Bulk Data\nor\nDate Sheet\n(.xlsx)',
    this.fileName,
    this.uploading = false,
    this.errorMessage,
  });

  final VoidCallback onTap;
  final String title;
  final String? fileName;
  final bool uploading;
  final String? errorMessage;

  @override
  Widget build(BuildContext context) {
    IconData icon = Icons.file_upload_outlined;
    String heading = title;
    String hint = 'Tap to browse';
    final String? chosen = fileName;
    if (chosen != null) {
      icon = Icons.description_outlined;
      heading = chosen;
      hint = 'Tap to choose another file';
    }
    if (uploading) {
      hint = 'Uploading...';
    }

    final List<Widget> content = [
      CircleAvatar(
        radius: AppSizes.avatar - 8,
        backgroundColor: AppColors.surfaceMuted,
        child: Icon(icon, size: AppSpacing.xxl + 8, color: AppColors.primary),
      ),
      const SizedBox(height: AppSpacing.lg),
      Text(
        heading,
        textAlign: TextAlign.center,
        style: AppTextStyles.cardTitle.copyWith(color: AppColors.primary),
      ),
      const SizedBox(height: AppSpacing.xs),
      Text(hint, style: AppTextStyles.bodySmall),
    ];
    if (uploading) {
      content.add(const SizedBox(height: AppSpacing.md));
      content.add(const LinearProgressIndicator());
    }

    VoidCallback? action = onTap;
    if (uploading) {
      action = null;
    }
    Color outline = AppColors.primary;
    if (errorMessage != null) {
      outline = AppColors.errorText;
    }

    final List<Widget> column = [
      InkWell(
        onTap: action,
        borderRadius: BorderRadius.circular(AppRadius.xl),
        child: Container(
          width: double.infinity,
          padding: const EdgeInsets.all(AppSpacing.xxl * 2),
          decoration: ShapeDecoration(
            color: AppColors.surface,
            shape: DashedBorder(color: outline, radius: AppRadius.xl),
          ),
          child: Column(children: content),
        ),
      ),
    ];
    final String? problem = errorMessage;
    if (problem != null) {
      column.add(const SizedBox(height: AppSpacing.md));
      column.add(AppBanner(message: problem, tone: BannerTone.error));
    }
    return Column(mainAxisSize: MainAxisSize.min, children: column);
  }
}

// File name with the number of rows found.
//
// Used in: workbook preview and datesheet preview.
class FileNameRow extends StatelessWidget {
  const FileNameRow({super.key, required this.fileName, this.rowCountLabel});

  final String fileName;
  final String? rowCountLabel;

  @override
  Widget build(BuildContext context) {
    final List<Widget> row = [
      const Icon(
        Icons.description_outlined,
        size: AppSizes.iconSmall,
        color: AppColors.primary,
      ),
      const SizedBox(width: AppSpacing.xs),
      Expanded(
        child: Text(
          fileName,
          overflow: TextOverflow.ellipsis,
          style: AppTextStyles.buttonSmall.copyWith(
            decoration: TextDecoration.underline,
          ),
        ),
      ),
    ];
    final String? count = rowCountLabel;
    if (count != null) {
      row.add(Text(count, style: AppTextStyles.caption));
    }
    return Row(children: row);
  }
}
