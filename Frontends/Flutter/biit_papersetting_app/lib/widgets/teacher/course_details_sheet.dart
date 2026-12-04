import 'package:material_ui/material_ui.dart';

import '../../theme/app_colors.dart';
import '../../theme/app_dimensions.dart';
import '../../theme/app_typography.dart';
import '../shared/app_banner.dart';
import '../shared/bottom_sheet_frame.dart';
import '../shared/person_row.dart';
import '../shared/section_card.dart';
import '../shared/segment_tabs.dart';
import '../shared/state_views.dart';
import '../shared/status_badge.dart';

// A teacher of the course and their topic coverage status.
class CourseTeacher {
  const CourseTeacher(this.name, {required this.submitted, this.onRemind});

  final String name;
  final bool submitted;
  // Null hides "Send Reminder": only the Director can send one (gap 8).
  final VoidCallback? onRemind;
}

// Which teachers covered one topic.
class TopicCoverage {
  const TopicCoverage(this.topic, this.covered);

  final String topic;
  // Same order as the teachers list.
  final List<bool> covered;
}

// Course summary with the tabs Teachers, Common Topics and Topics Detail.
//
// Used in: the "i" button on teacher, Director and HOD course cards.
class CourseDetailsSheet extends StatefulWidget {
  const CourseDetailsSheet({
    super.key,
    required this.courseCode,
    required this.courseTitle,
    required this.dueLabel,
    required this.examLine,
    required this.statusLabel,
    required this.statusTone,
    required this.teachers,
    required this.commonTopics,
    required this.topicDetails,
    this.notes = const [],
    this.ready = false,
  });

  final String courseCode;
  final String courseTitle;
  final String dueLabel;
  // For example "Final Exam • Fall 2026".
  final String examLine;
  final String statusLabel;
  final StatusTone statusTone;
  final List<CourseTeacher> teachers;
  final List<String> commonTopics;
  final List<TopicCoverage> topicDetails;
  // What blocks drafting, or that it can start.
  final List<String> notes;
  final bool ready;

  @override
  State<CourseDetailsSheet> createState() {
    return _CourseDetailsSheetState();
  }
}

class _CourseDetailsSheetState extends State<CourseDetailsSheet> {
  int _tab = 0;

  @override
  Widget build(BuildContext context) {
    final List<Widget> children = [
      _header(),
      const SizedBox(height: AppSpacing.md),
    ];
    if (widget.notes.isNotEmpty) {
      BannerTone tone = BannerTone.caution;
      if (widget.ready) {
        tone = BannerTone.success;
      }
      children.add(AppBanner(message: widget.notes.join('\n'), tone: tone));
      children.add(const SizedBox(height: AppSpacing.md));
    }
    children.addAll([
      UnderlineTabs(
        labels: const ['Teachers', 'Common Topics', 'Topics Detail'],
        selectedIndex: _tab,
        onSelected: (int index) {
          setState(() {
            _tab = index;
          });
        },
      ),
      const SizedBox(height: AppSpacing.md),
    ]);
    if (_tab == 0) {
      children.addAll(_teachersTab());
    } else if (_tab == 1) {
      children.addAll(_commonTab());
    } else {
      children.addAll(_detailTab());
    }
    return BottomSheetFrame(title: 'Course Details', children: children);
  }

  Widget _header() {
    return SectionCard(
      outline: AppColors.border,
      shadow: false,
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Row(
            children: [
              Expanded(
                child: Text(widget.courseCode, style: AppTextStyles.label),
              ),
              Text(widget.dueLabel, style: AppTextStyles.caption),
            ],
          ),
          Text(widget.courseTitle, style: AppTextStyles.sectionTitle),
          Text(widget.examLine, style: AppTextStyles.bodySmall),
          const SizedBox(height: AppSpacing.xs),
          StatusBadge(label: widget.statusLabel, tone: widget.statusTone),
        ],
      ),
    );
  }

  List<Widget> _teachersTab() {
    final List<Widget> rows = [];
    int waiting = 0;
    for (final CourseTeacher teacher in widget.teachers) {
      String badge = 'Marked their topics';
      StatusTone tone = StatusTone.success;
      String? action;
      if (!teacher.submitted) {
        waiting = waiting + 1;
        badge = 'Pending';
        tone = StatusTone.warning;
        if (teacher.onRemind != null) {
          action = 'Send Reminder';
        }
      }
      rows.add(
        PersonRow(
          name: teacher.name,
          badgeLabel: badge,
          badgeTone: tone,
          actionLabel: action,
          onAction: teacher.onRemind,
        ),
      );
    }
    if (waiting > 0) {
      String text = 'Waiting for $waiting teachers.';
      if (waiting == 1) {
        text = 'Waiting for 1 teacher.';
      }
      rows.insert(
        0,
        Padding(
          padding: const EdgeInsets.only(bottom: AppSpacing.md),
          child: AppBanner(message: text, tone: BannerTone.caution),
        ),
      );
    }
    if (widget.teachers.isNotEmpty) {
      final int marked = widget.teachers.length - waiting;
      rows.insert(
        0,
        Padding(
          padding: const EdgeInsets.only(bottom: AppSpacing.xs),
          child: Text(
            '$marked of ${widget.teachers.length} teachers marked their topics.',
            style: AppTextStyles.caption,
          ),
        ),
      );
    }
    if (widget.teachers.isEmpty) {
      rows.add(
        const EmptyState(
          title: 'No teachers',
          message: 'No teachers are assigned to this course.',
          icon: Icons.people_outline,
        ),
      );
    }
    return rows;
  }

  List<Widget> _commonTab() {
    if (widget.commonTopics.isEmpty) {
      return const [
        EmptyState(
          title: 'No common topics',
          message: 'Common topics appear after teachers submit coverage.',
          icon: Icons.topic_outlined,
        ),
      ];
    }
    final List<Widget> rows = [];
    for (final String topic in widget.commonTopics) {
      rows.add(
        Padding(
          padding: const EdgeInsets.symmetric(vertical: AppSpacing.xs),
          child: Row(
            children: [
              const Icon(
                Icons.check_circle,
                size: AppSizes.icon,
                color: AppColors.successText,
              ),
              const SizedBox(width: AppSpacing.md),
              Expanded(child: Text(topic, style: AppTextStyles.body)),
            ],
          ),
        ),
      );
    }
    return rows;
  }

  // A table: topic names on the left, one column per teacher.
  List<Widget> _detailTab() {
    if (widget.topicDetails.isEmpty || widget.teachers.isEmpty) {
      return const [
        EmptyState(
          title: 'No topic detail',
          message: 'No coverage has been submitted yet.',
          icon: Icons.grid_on,
        ),
      ];
    }
    final List<Widget> heading = [
      const Expanded(flex: 3, child: Text('Topic', style: AppTextStyles.label)),
    ];
    for (final CourseTeacher teacher in widget.teachers) {
      heading.add(
        Expanded(
          child: Text(
            teacher.name,
            maxLines: 2,
            textAlign: TextAlign.center,
            overflow: TextOverflow.ellipsis,
            style: AppTextStyles.caption,
          ),
        ),
      );
    }
    final List<Widget> rows = [Row(children: heading), const Divider()];
    for (final TopicCoverage item in widget.topicDetails) {
      final List<Widget> cells = [
        Expanded(
          flex: 3,
          child: Text(item.topic, style: AppTextStyles.bodySmall),
        ),
      ];
      for (final bool covered in item.covered) {
        IconData icon = Icons.remove;
        Color color = AppColors.textInactive;
        if (covered) {
          icon = Icons.check;
          color = AppColors.successText;
        }
        cells.add(
          Expanded(
            child: Icon(icon, size: AppSizes.icon, color: color),
          ),
        );
      }
      rows.add(
        Padding(
          padding: const EdgeInsets.symmetric(vertical: AppSpacing.xs),
          child: Row(children: cells),
        ),
      );
    }
    return rows;
  }
}
