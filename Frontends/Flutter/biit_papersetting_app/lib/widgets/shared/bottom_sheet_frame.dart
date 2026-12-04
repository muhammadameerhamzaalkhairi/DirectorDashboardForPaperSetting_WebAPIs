import 'package:material_ui/material_ui.dart';

import '../../theme/app_colors.dart';
import '../../theme/app_dimensions.dart';
import '../../theme/app_typography.dart';
import 'app_button.dart';
import 'circle_icon_button.dart';

// Opens any widget as a tall bottom sheet and returns what it closes with.
//
// Used in: every bottom sheet of every role.
Future<T?> showAppSheet<T>(BuildContext context, Widget sheet) {
  return showModalBottomSheet<T>(
    context: context,
    // Allows the sheet to be taller than half of the screen.
    isScrollControlled: true,
    useSafeArea: true,
    constraints: const BoxConstraints(maxWidth: AppSizes.designWidth),
    builder: (BuildContext sheetContext) {
      return Padding(
        // Moves the sheet above the keyboard.
        padding: EdgeInsets.only(
          bottom: MediaQuery.of(sheetContext).viewInsets.bottom,
        ),
        child: sheet,
      );
    },
  );
}

// The common layout of a bottom sheet: drag handle, title, close button, a
// scrolling body and an optional footer that stays at the bottom.
//
// Used in: topics, CLO manager, course details, comments, similarity,
// submission checklist, archive preview, review, handover, remove question.
class BottomSheetFrame extends StatelessWidget {
  const BottomSheetFrame({
    super.key,
    required this.title,
    required this.children,
    this.subtitle,
    this.titleBadge,
    this.footer,
    this.closeAsIcon = false,
  });

  final String title;
  final String? subtitle;
  // Optional pill next to the title, for example "Approved".
  final Widget? titleBadge;
  final List<Widget> children;
  final Widget? footer;
  // Shows a round X instead of the "Close" button.
  final bool closeAsIcon;

  @override
  Widget build(BuildContext context) {
    // ---------- Title, badge and subtitle ----------
    final List<Widget> titleRow = [
      Flexible(
        child: Text(
          title,
          style: AppTextStyles.sectionTitle.copyWith(color: AppColors.primary),
        ),
      ),
    ];
    final Widget? badge = titleBadge;
    if (badge != null) {
      titleRow.add(const SizedBox(width: AppSpacing.xs));
      titleRow.add(badge);
    }
    final List<Widget> titles = [Row(children: titleRow)];
    final String? second = subtitle;
    if (second != null) {
      titles.add(Text(second, style: AppTextStyles.caption));
    }

    // ---------- Close control ----------
    Widget close = AppButton(
      label: 'Close',
      variant: AppButtonVariant.light,
      size: AppButtonSize.small,
      pill: true,
      onPressed: () {
        Navigator.pop(context);
      },
    );
    if (closeAsIcon) {
      close = CircleIconButton(
        icon: Icons.close,
        tooltip: 'Close',
        onPressed: () {
          Navigator.pop(context);
        },
      );
    }

    final List<Widget> column = [
      const SheetDragHandle(),
      Padding(
        padding: const EdgeInsets.symmetric(horizontal: AppSpacing.screen),
        child: Row(
          children: [
            Expanded(
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: titles,
              ),
            ),
            close,
          ],
        ),
      ),
      const SizedBox(height: AppSpacing.md),
      // The body takes only the height it needs and scrolls when too tall.
      Flexible(
        child: ListView(
          shrinkWrap: true,
          padding: const EdgeInsets.fromLTRB(
            AppSpacing.screen,
            0,
            AppSpacing.screen,
            AppSpacing.lg,
          ),
          children: children,
        ),
      ),
    ];
    final Widget? bottom = footer;
    if (bottom != null) {
      column.add(const Divider());
      column.add(
        Padding(
          padding: const EdgeInsets.all(AppSpacing.screen),
          child: bottom,
        ),
      );
    }

    return Column(
      mainAxisSize: MainAxisSize.min,
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: column,
    );
  }
}

// The small grey bar at the top of a sheet.
class SheetDragHandle extends StatelessWidget {
  const SheetDragHandle({super.key});

  @override
  Widget build(BuildContext context) {
    return Center(
      child: Container(
        width: AppSizes.dragHandleWidth,
        height: AppSizes.dragHandleHeight,
        margin: const EdgeInsets.symmetric(vertical: AppSpacing.md),
        decoration: BoxDecoration(
          color: AppColors.dragHandle,
          borderRadius: BorderRadius.circular(AppRadius.pill),
        ),
      ),
    );
  }
}
