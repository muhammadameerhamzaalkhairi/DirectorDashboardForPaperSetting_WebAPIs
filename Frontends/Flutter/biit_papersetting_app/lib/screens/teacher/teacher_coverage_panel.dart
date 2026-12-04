import 'package:material_ui/material_ui.dart';

import '../../models/course_exam.dart';
import '../../models/coverage.dart';
import '../../services/api_exception.dart';
import '../../services/auth_service.dart';
import '../../services/teacher_service.dart';
import '../../widgets/shared/app_dropdown.dart';
import '../../widgets/shared/bottom_sheet_frame.dart';
import '../../widgets/shared/confirm_dialog.dart';
import '../../widgets/shared/state_views.dart';
import '../../widgets/teacher/coverage_sheet.dart';

// Loads the teacher's coverage of a course exam and submits the ticked topics.
class TeacherCoveragePanel extends StatefulWidget {
  const TeacherCoveragePanel({
    super.key,
    required this.auth,
    required this.exam,
  });

  final AuthService auth;
  final CourseExam exam;

  @override
  State<TeacherCoveragePanel> createState() {
    return _TeacherCoveragePanelState();
  }
}

class _TeacherCoveragePanelState extends State<TeacherCoveragePanel> {
  static const String _covered = 'COVERED';

  late final TeacherService _teacher;
  TeacherCoverage? _coverage;
  String? _error;
  // The shown section, by teaching assignment id.
  int? _sectionId;
  // Unsubmitted ticks, kept while the teacher looks at another section.
  final Map<int, Set<int>> _drafts = {};

  @override
  void initState() {
    super.initState();
    _teacher = TeacherService(client: widget.auth.client);
    _load();
  }

  Future<void> _load() async {
    setState(() {
      _error = null;
    });
    try {
      final TeacherCoverage coverage = await _teacher.loadCoverage(
        widget.exam.courseExamId,
      );
      if (mounted) {
        setState(() {
          _coverage = coverage;
          if (coverage.sections.isNotEmpty) {
            _sectionId ??= coverage.sections.first.teachingAssignmentId;
          }
        });
      }
    } on ApiException catch (error) {
      if (mounted) {
        setState(() {
          _error = error.message;
        });
      }
    }
  }

  SectionCoverage? _section(TeacherCoverage coverage, int? id) {
    for (final SectionCoverage section in coverage.sections) {
      if (section.teachingAssignmentId == id) {
        return section;
      }
    }
    return null;
  }

  // The topics without a parent; only these have tick boxes.
  List<OutlineTopic> _mainTopics(TeacherCoverage coverage) {
    final List<OutlineTopic> topics = [];
    for (final OutlineTopic topic in coverage.topics) {
      if (topic.parentId == null) {
        topics.add(topic);
      }
    }
    return topics;
  }

  // Every subtopic below a topic, at any depth.
  List<OutlineTopic> _below(TeacherCoverage coverage, int topicId) {
    final List<OutlineTopic> found = [];
    for (final OutlineTopic topic in coverage.topics) {
      if (topic.parentId == topicId) {
        found.add(topic);
        found.addAll(_below(coverage, topic.topicId));
      }
    }
    return found;
  }

  List<CoverageWeek> _weeks(TeacherCoverage coverage) {
    final Map<String, List<CoverageTopic>> weeks = {};
    for (final OutlineTopic topic in _mainTopics(coverage)) {
      String label = 'Other topics';
      if (topic.week != null) {
        label = 'Week ${topic.week}';
      }
      final List<String> subtopics = [];
      for (final OutlineTopic child in _below(coverage, topic.topicId)) {
        subtopics.add(child.title);
      }
      final List<CoverageTopic> list = weeks[label] ?? [];
      list.add(CoverageTopic(topic.topicId, topic.title, subtopics: subtopics));
      weeks[label] = list;
    }
    final List<CoverageWeek> result = [];
    for (final MapEntry<String, List<CoverageTopic>> entry in weeks.entries) {
      result.add(CoverageWeek(entry.key, entry.value));
    }
    return result;
  }

  Set<int> _savedTicks(TeacherCoverage coverage, SectionCoverage section) {
    final Set<int> ticks = {};
    for (final OutlineTopic topic in _mainTopics(coverage)) {
      if (section.statuses[topic.topicId] == _covered) {
        ticks.add(topic.topicId);
      }
    }
    return ticks;
  }

  // What to store for a section. A ticked topic covers its subtopics. A topic
  // that stays unticked keeps what was recorded, such as "in progress".
  Map<int, String> _statuses(
    TeacherCoverage coverage,
    SectionCoverage section,
    Set<int> ticked,
  ) {
    final Map<int, String> result = {};
    for (final OutlineTopic topic in _mainTopics(coverage)) {
      final List<int> ids = [topic.topicId];
      for (final OutlineTopic child in _below(coverage, topic.topicId)) {
        ids.add(child.topicId);
      }
      final bool wasTicked = section.statuses[topic.topicId] == _covered;
      for (final int id in ids) {
        if (ticked.contains(topic.topicId)) {
          result[id] = _covered;
        } else if (!wasTicked) {
          final String? before = section.statuses[id];
          if (before != null) {
            result[id] = before;
          }
        }
      }
    }
    return result;
  }

  // Returns null when it worked, or the message to show.
  Future<String?> _submit(Set<int> ticked, bool allSections) async {
    final TeacherCoverage? coverage = _coverage;
    if (coverage == null) {
      return 'The topics are still loading.';
    }
    final List<SectionCoverage> targets = [];
    for (final SectionCoverage section in coverage.sections) {
      if (allSections || section.teachingAssignmentId == _sectionId) {
        targets.add(section);
      }
    }
    if (ticked.isEmpty) {
      final bool sure = await showConfirmDialog(
        context,
        ConfirmDialog(
          title: 'Submit with no topics?',
          message:
              'This records that nothing was covered, so the common paper '
              'would have no topic to test.',
          confirmLabel: 'Submit',
          onConfirm: (String comment) async {
            return null;
          },
        ),
      );
      if (!sure) {
        return 'Nothing was submitted. Tick the covered topics first.';
      }
    }
    final List<String> done = [];
    for (final SectionCoverage section in targets) {
      try {
        await _teacher.submitCoverage(
          widget.exam.courseExamId,
          section.teachingAssignmentId,
          _statuses(coverage, section, ticked),
        );
        done.add(section.sectionName);
      } on ApiException catch (error) {
        // Reload quietly: coverage may have been locked meanwhile.
        await _load();
        String message = '${section.sectionName}: ${error.message}';
        if (done.isNotEmpty) {
          message = 'Submitted ${done.join(', ')}. $message';
        }
        return message;
      }
    }
    return null;
  }

  @override
  Widget build(BuildContext context) {
    final TeacherCoverage? coverage = _coverage;
    SectionCoverage? section;
    if (coverage != null) {
      section = _section(coverage, _sectionId);
    }
    if (coverage == null || section == null || coverage.topics.isEmpty) {
      Widget content = const LoadingView();
      if (coverage != null) {
        content = const EmptyState(
          title: 'No topics',
          message: 'This course outline has no topics to mark.',
        );
      }
      final String? failure = _error;
      if (failure != null) {
        content = ErrorState(message: failure, onRetry: _load);
      }
      return BottomSheetFrame(
        title: 'Mark your covered Topics',
        subtitle: widget.exam.courseTitle,
        children: [content],
      );
    }

    final List<DropdownOption<int>> sections = [];
    for (final SectionCoverage item in coverage.sections) {
      sections.add(DropdownOption(item.teachingAssignmentId, item.sectionName));
    }
    String? note = '${section.sectionName}: not submitted yet.';
    if (section.submitted) {
      note =
          '${section.sectionName}: submitted. You can change it until '
          'drafting starts.';
    }
    if (coverage.scopeLocked) {
      // The sheet's lock banner already says why.
      note = null;
    }
    final int id = section.teachingAssignmentId;
    Set<int> ticks = _savedTicks(coverage, section);
    if (!coverage.scopeLocked) {
      ticks = _drafts[id] ?? ticks;
    }
    return CoverageSheet(
      // A new key gives each section its own tick boxes.
      key: ValueKey<int>(id),
      courseTitle: widget.exam.courseTitle,
      weeks: _weeks(coverage),
      initiallyCovered: ticks,
      sections: sections,
      sectionId: id,
      note: note,
      locked: coverage.scopeLocked,
      onTicked: (Set<int> chosen) {
        _drafts[id] = chosen;
      },
      onSectionChanged: (int? chosen) {
        setState(() {
          _sectionId = chosen;
        });
      },
      onSubmit: _submit,
    );
  }
}
