import 'package:material_ui/material_ui.dart';

import '../../theme/app_colors.dart';
import '../../theme/app_dimensions.dart';
import '../../theme/app_typography.dart';
import '../shared/app_banner.dart';
import '../shared/app_button.dart';
import '../shared/app_dropdown.dart';

// Saves the chosen session. It returns null when it worked, or a message.
typedef SessionSaveAction = Future<String?> Function(int year, String season);

// "Session settings": current session, Year, Session, Cancel and Save.
// The API cannot change the current exam from here (gap 5), so passing
// onSave: null makes it read-only: current session, explanation and "Close".
//
// Used in: Data Cell profile.
class SessionSettingsDialog extends StatefulWidget {
  const SessionSettingsDialog({
    super.key,
    required this.currentSession,
    this.years = const [],
    this.seasons = const [],
    this.onSave,
  });

  final String? currentSession;
  final List<int> years;
  final List<String> seasons;
  final SessionSaveAction? onSave;

  @override
  State<SessionSettingsDialog> createState() {
    return _SessionSettingsDialogState();
  }
}

class _SessionSettingsDialogState extends State<SessionSettingsDialog> {
  int? _year;
  String? _season;
  bool _busy = false;
  String? _error;

  Future<void> _save() async {
    final int? year = _year;
    final String? season = _season;
    final SessionSaveAction? action = widget.onSave;
    if (action == null) {
      return;
    }
    if (year == null || season == null) {
      setState(() {
        _error = 'Choose both the year and the session.';
      });
      return;
    }
    setState(() {
      _busy = true;
      _error = null;
    });
    final String? problem = await action(year, season);
    if (!mounted) {
      return;
    }
    if (problem == null) {
      Navigator.pop(context, true);
    } else {
      setState(() {
        _busy = false;
        _error = problem;
      });
    }
  }

  @override
  Widget build(BuildContext context) {
    final List<DropdownOption<int>> years = [];
    for (final int year in widget.years) {
      years.add(DropdownOption<int>(year, '$year'));
    }
    final List<DropdownOption<String>> seasons = [];
    for (final String season in widget.seasons) {
      seasons.add(DropdownOption<String>(season, season));
    }

    final List<Widget> column = [
      const Text('Session settings', style: AppTextStyles.dialogTitle),
      const SizedBox(height: AppSpacing.xs),
      Text(
        'Choose the academic session used for paper making.',
        style: AppTextStyles.body.copyWith(color: AppColors.textSlate),
      ),
      const SizedBox(height: AppSpacing.lg),
      Container(
        width: double.infinity,
        padding: const EdgeInsets.all(AppSpacing.md),
        decoration: BoxDecoration(
          color: AppColors.surfaceMuted,
          borderRadius: BorderRadius.circular(AppRadius.button),
        ),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            const Text('CURRENT SESSION', style: AppTextStyles.caption),
            Text(
              widget.currentSession ?? 'Not set yet',
              style: AppTextStyles.button.copyWith(color: AppColors.primary),
            ),
          ],
        ),
      ),
    ];

    if (widget.onSave != null) {
      column.addAll([
        const SizedBox(height: AppSpacing.lg),
        AppDropdown<int>(
          label: 'Year *',
          options: years,
          value: _year,
          onChanged: (int? value) {
            setState(() {
              _year = value;
            });
          },
        ),
        const SizedBox(height: AppSpacing.lg),
        AppDropdown<String>(
          label: 'Session *',
          options: seasons,
          value: _season,
          onChanged: (String? value) {
            setState(() {
              _season = value;
            });
          },
        ),
        const SizedBox(height: AppSpacing.md),
        const Text(
          'Save session updates the current session above.',
          style: AppTextStyles.caption,
        ),
      ]);
    } else {
      column.add(const SizedBox(height: AppSpacing.md));
      column.add(
        const AppBanner(
          message: 'The current session changes when a datesheet is confirmed.',
          tone: BannerTone.info,
        ),
      );
    }
    final String? problem = _error;
    if (problem != null) {
      column.add(const SizedBox(height: AppSpacing.md));
      column.add(AppBanner(message: problem, tone: BannerTone.error));
    }

    VoidCallback? cancel = () {
      Navigator.pop(context, false);
    };
    if (_busy) {
      cancel = null;
    }
    column.add(const SizedBox(height: AppSpacing.xxl));
    if (widget.onSave == null) {
      column.add(AppButton(label: 'Close', expand: true, onPressed: cancel));
    } else {
      column.add(
        Row(
          children: [
            Expanded(
              flex: 2,
              child: AppButton(
                label: 'Cancel',
                variant: AppButtonVariant.light,
                expand: true,
                onPressed: cancel,
              ),
            ),
            const SizedBox(width: AppSpacing.md),
            Expanded(
              flex: 3,
              child: AppButton(
                label: 'Save session',
                expand: true,
                busy: _busy,
                onPressed: _save,
              ),
            ),
          ],
        ),
      );
    }

    return Dialog(
      insetPadding: const EdgeInsets.all(AppSpacing.screen),
      child: SingleChildScrollView(
        padding: const EdgeInsets.all(AppSpacing.xxl),
        child: Column(
          mainAxisSize: MainAxisSize.min,
          crossAxisAlignment: CrossAxisAlignment.start,
          children: column,
        ),
      ),
    );
  }
}
