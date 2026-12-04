import 'package:material_ui/material_ui.dart';

import '../../theme/app_colors.dart';
import '../../theme/app_dimensions.dart';
import '../../theme/app_typography.dart';
import '../shared/app_banner.dart';
import '../shared/app_button.dart';
import '../shared/app_dropdown.dart';
import '../shared/app_text_field.dart';
import '../shared/bottom_sheet_frame.dart';
import '../shared/state_views.dart';

// A topic that can be marked as covered, with its read-only subtopics.
class CoverageTopic {
  const CoverageTopic(this.id, this.name, {this.subtopics = const []});

  final int id;
  final String name;
  final List<String> subtopics;
}

// The topics of one week.
class CoverageWeek {
  const CoverageWeek(this.label, this.topics);

  final String label;
  final List<CoverageTopic> topics;
}

// Saves the covered topics. It returns null when it worked, or a message.
typedef CoverageAction = Future<String?> Function(
  Set<int> topicIds,
  bool allSections,
);

// Marks covered topics week by week.
//
// Used in: teacher "Topics" on a course card.
class CoverageSheet extends StatefulWidget {
  const CoverageSheet({
    super.key,
    required this.weeks,
    required this.initiallyCovered,
    required this.sections,
    required this.sectionId,
    required this.onSectionChanged,
    required this.onSubmit,
    this.locked = false,
    this.courseTitle,
    this.note,
    this.onTicked,
  });

  final List<CoverageWeek> weeks;
  final Set<int> initiallyCovered;
  final List<DropdownOption<int>> sections;
  final int? sectionId;
  // The screen reloads the sheet for the new section.
  final ValueChanged<int?> onSectionChanged;
  final CoverageAction onSubmit;
  // True when coverage can no longer be changed.
  final bool locked;
  final String? courseTitle;
  // Submission state of the shown section.
  final String? note;
  // Tells the screen the ticks, so they survive a section change.
  final ValueChanged<Set<int>>? onTicked;

  @override
  State<CoverageSheet> createState() {
    return _CoverageSheetState();
  }
}

class _CoverageSheetState extends State<CoverageSheet> {
  late final Set<int> _covered = Set<int>.of(widget.initiallyCovered);
  bool _allSections = false;
  String _search = '';
  bool _busy = false;
  String? _error;

  // Every topic of every week.
  List<CoverageTopic> _allTopics() {
    final List<CoverageTopic> topics = [];
    for (final CoverageWeek week in widget.weeks) {
      topics.addAll(week.topics);
    }
    return topics;
  }

  // The "select all" box: true, false, or null when only some are ticked.
  bool? _allState() {
    int ticked = 0;
    final List<CoverageTopic> topics = _allTopics();
    for (final CoverageTopic topic in topics) {
      if (_covered.contains(topic.id)) {
        ticked = ticked + 1;
      }
    }
    if (ticked == 0) {
      return false;
    }
    if (ticked == topics.length) {
      return true;
    }
    return null;
  }

  void _tellTicks() {
    final ValueChanged<Set<int>>? tell = widget.onTicked;
    if (tell != null) {
      tell(Set<int>.of(_covered));
    }
  }

  void _toggleAll() {
    final bool selectAll = _allState() != true;
    setState(() {
      for (final CoverageTopic topic in _allTopics()) {
        if (selectAll) {
          _covered.add(topic.id);
        } else {
          _covered.remove(topic.id);
        }
      }
    });
    _tellTicks();
  }

  Future<void> _submit() async {
    setState(() {
      _busy = true;
      _error = null;
    });
    final String? problem = await widget.onSubmit(_covered, _allSections);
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
    final int total = _allTopics().length;
    final List<Widget> children = [];
    if (widget.locked) {
      children.add(
        const AppBanner(
          message: 'Topic coverage is locked and cannot be changed.',
          tone: BannerTone.caution,
        ),
      );
      children.add(const SizedBox(height: AppSpacing.md));
    }

    ValueChanged<bool?>? changeAllSections = (bool? value) {
      setState(() {
        _allSections = value == true;
      });
    };
    ValueChanged<bool?>? toggleAll = (bool? value) {
      _toggleAll();
    };
    if (widget.locked) {
      changeAllSections = null;
      toggleAll = null;
    }

    children.add(
      AppSearchField(
        hint: 'Search topics',
        onChanged: (String value) {
          setState(() {
            _search = value.trim().toLowerCase();
          });
        },
      ),
    );
    children.add(const SizedBox(height: AppSpacing.md));
    children.add(
      AppDropdown<int>(
        label: 'Section',
        options: widget.sections,
        value: widget.sectionId,
        onChanged: widget.onSectionChanged,
      ),
    );
    children.add(
      Row(
        children: [
          Checkbox(value: _allSections, onChanged: changeAllSections),
          const Expanded(
            child: Text(
              'Apply same selection to all sections',
              style: AppTextStyles.bodySmall,
            ),
          ),
        ],
      ),
    );
    children.add(
      Row(
        children: [
          Checkbox(value: _allState(), tristate: true, onChanged: toggleAll),
          Expanded(
            child: Text(
              'Selected: ${_covered.length} of $total topics',
              style: AppTextStyles.label,
            ),
          ),
        ],
      ),
    );

    final String? state = widget.note;
    if (state != null) {
      children.add(Text(state, style: AppTextStyles.caption));
      children.add(const SizedBox(height: AppSpacing.xs));
    }

    int shown = 0;
    for (final CoverageWeek week in widget.weeks) {
      final Widget? tile = _week(week);
      if (tile != null) {
        children.add(tile);
        shown = shown + 1;
      }
    }
    if (shown == 0) {
      children.add(
        const EmptyState(
          title: 'No topics found',
          message: 'Try a different search.',
          icon: Icons.search_off,
        ),
      );
    }
    final String? problem = _error;
    if (problem != null) {
      children.add(AppBanner(message: problem, tone: BannerTone.error));
    }

    VoidCallback? submit = _submit;
    if (widget.locked) {
      submit = null;
    }
    return BottomSheetFrame(
      title: 'Mark your covered Topics',
      subtitle: widget.courseTitle,
      footer: AppButton(
        label: 'Submit your marked topics',
        expand: true,
        busy: _busy,
        onPressed: submit,
      ),
      children: children,
    );
  }

  // A week with its topics that match the search, or null when none match.
  Widget? _week(CoverageWeek week) {
    final List<Widget> rows = [];
    for (final CoverageTopic topic in week.topics) {
      if (_search.isEmpty || topic.name.toLowerCase().contains(_search)) {
        rows.add(_topic(topic));
      }
    }
    if (rows.isEmpty) {
      return null;
    }
    return ExpansionTile(
      title: Text(week.label, style: AppTextStyles.cardTitle),
      initiallyExpanded: true,
      tilePadding: EdgeInsets.zero,
      shape: const Border(),
      children: rows,
    );
  }

  Widget _topic(CoverageTopic topic) {
    ValueChanged<bool?>? change = (bool? value) {
      setState(() {
        if (value == true) {
          _covered.add(topic.id);
        } else {
          _covered.remove(topic.id);
        }
      });
      _tellTicks();
    };
    if (widget.locked) {
      change = null;
    }
    final List<Widget> column = [
      Row(
        children: [
          Checkbox(value: _covered.contains(topic.id), onChanged: change),
          Expanded(child: Text(topic.name, style: AppTextStyles.button)),
        ],
      ),
    ];
    for (final String subtopic in topic.subtopics) {
      column.add(
        Padding(
          padding: const EdgeInsets.only(
            left: AppSizes.avatarLarge - AppSpacing.xl,
            bottom: AppSpacing.xxs,
          ),
          child: Align(
            alignment: Alignment.centerLeft,
            child: Text(
              '• $subtopic',
              style: AppTextStyles.bodySmall.copyWith(
                color: AppColors.textSecondary,
              ),
            ),
          ),
        ),
      );
    }
    return Column(children: column);
  }
}
