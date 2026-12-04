import 'package:material_ui/material_ui.dart';

import '../../theme/app_colors.dart';
import '../../theme/app_dimensions.dart';

// The tools shown under a question text box.
enum EditorTool {
  paste,
  bold,
  italic,
  underline,
  bullets,
  numbers,
  image,
  more,
}

// The toolbar under the question text. Only tools listed in enabledTools can
// be tapped; the others are greyed out. Text formatting has no API support
// yet (see docs/design_inventory.md, gap 11).
//
// Used in: question editor and the Director's inline question editing.
class EditorToolbar extends StatelessWidget {
  const EditorToolbar({
    super.key,
    required this.onTool,
    this.enabledTools = const {EditorTool.paste, EditorTool.image},
  });

  final ValueChanged<EditorTool> onTool;
  final Set<EditorTool> enabledTools;

  @override
  Widget build(BuildContext context) {
    final List<Widget> buttons = [
      _button(EditorTool.paste, Icons.content_paste, 'Paste'),
      _button(EditorTool.bold, Icons.format_bold, 'Bold'),
      _button(EditorTool.italic, Icons.format_italic, 'Italic'),
      _button(EditorTool.underline, Icons.format_underlined, 'Underline'),
      _button(EditorTool.bullets, Icons.format_list_bulleted, 'Bullet list'),
      _button(EditorTool.numbers, Icons.format_list_numbered, 'Numbered list'),
      _button(
        EditorTool.image,
        Icons.add_photo_alternate_outlined,
        'Add image',
      ),
      _button(EditorTool.more, Icons.more_horiz, 'More'),
    ];
    return Container(
      height: AppSizes.button,
      decoration: BoxDecoration(
        color: AppColors.surface,
        borderRadius: BorderRadius.circular(AppRadius.md),
        border: Border.all(color: AppColors.borderInput),
      ),
      child: Row(children: buttons),
    );
  }

  // Every tool gets an equal share of the width.
  Widget _button(EditorTool tool, IconData icon, String tooltip) {
    VoidCallback? action;
    if (enabledTools.contains(tool)) {
      action = () {
        onTool(tool);
      };
    }
    return Expanded(
      child: IconButton(
        onPressed: action,
        tooltip: tooltip,
        padding: EdgeInsets.zero,
        color: AppColors.textPrimary,
        disabledColor: AppColors.textInactive,
        icon: Icon(icon, size: AppSizes.icon),
      ),
    );
  }
}
