import 'dart:typed_data';

import 'package:material_ui/material_ui.dart';

import '../../theme/app_colors.dart';
import '../../theme/app_dimensions.dart';
import '../../theme/app_typography.dart';

// One attached image. bytes is null while it is still downloading.
class QuestionImage {
  const QuestionImage(this.name, this.bytes, {this.onRemove});

  final String name;
  final Uint8List? bytes;
  // Null hides the remove button.
  final VoidCallback? onRemove;
}

// The images of a question, one under the other.
//
// Used in: question cards, question editor and the draft preview.
class QuestionImages extends StatelessWidget {
  const QuestionImages({super.key, required this.images});

  final List<QuestionImage> images;

  @override
  Widget build(BuildContext context) {
    final List<Widget> column = [];
    for (final QuestionImage image in images) {
      column.add(_tile(image));
    }
    return Column(mainAxisSize: MainAxisSize.min, children: column);
  }

  Widget _tile(QuestionImage image) {
    Widget picture = const Center(child: Icon(Icons.image_outlined));
    final Uint8List? data = image.bytes;
    if (data != null) {
      picture = Image.memory(
        data,
        fit: BoxFit.contain,
        errorBuilder: (BuildContext context, Object error, StackTrace? trace) {
          return const Center(child: Icon(Icons.broken_image_outlined));
        },
      );
    }
    final List<Widget> caption = [
      Expanded(
        child: Text(
          image.name,
          maxLines: 1,
          overflow: TextOverflow.ellipsis,
          style: AppTextStyles.caption,
        ),
      ),
    ];
    if (image.onRemove != null) {
      caption.add(
        IconButton(
          tooltip: 'Remove image',
          onPressed: image.onRemove,
          icon: const Icon(
            Icons.close,
            size: AppSizes.iconSmall,
            color: AppColors.danger,
          ),
        ),
      );
    }
    return Container(
      width: double.infinity,
      margin: const EdgeInsets.only(bottom: AppSpacing.xs),
      padding: const EdgeInsets.all(AppSpacing.xs),
      decoration: BoxDecoration(
        borderRadius: BorderRadius.circular(AppRadius.input),
        border: Border.all(color: AppColors.borderInput),
      ),
      child: Column(
        children: [
          SizedBox(height: AppSizes.questionImage, child: picture),
          Row(children: caption),
        ],
      ),
    );
  }
}
