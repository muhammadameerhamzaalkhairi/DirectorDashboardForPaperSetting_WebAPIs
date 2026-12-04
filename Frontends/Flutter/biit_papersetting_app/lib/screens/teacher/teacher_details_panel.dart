import 'package:material_ui/material_ui.dart';

import '../../models/course_exam.dart';
import '../../models/coverage.dart';
import '../../services/api_exception.dart';
import '../../services/auth_service.dart';
import '../../services/teacher_service.dart';
import '../../widgets/shared/bottom_sheet_frame.dart';
import '../../widgets/shared/state_views.dart';
import '../../widgets/shared/status_badge.dart';
import '../../widgets/teacher/course_details_sheet.dart';

// Loads every section's coverage and shows the course details.
class TeacherDetailsPanel extends StatefulWidget {
  const TeacherDetailsPanel({
    super.key,
    required this.auth,
    required this.exam,
    required this.statusLabel,
    required this.statusTone,
  });

  final AuthService auth;
  final CourseExam exam;
  final String statusLabel;
  final StatusTone statusTone;

  @override
  State<TeacherDetailsPanel> createState() {
    return _TeacherDetailsPanelState();
  }
}

class _TeacherDetailsPanelState extends State<TeacherDetailsPanel> {
  late final TeacherService _teacher;
  CoverageMatrix? _matrix;
  String? _error;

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
      final CoverageMatrix matrix = await _teacher.loadMatrix(
        widget.exam.courseExamId,
      );
      if (mounted) {
        setState(() {
          _matrix = matrix;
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

  // The sections of the course, grouped by their teacher.
  List<List<MatrixSection>> _byTeacher(CoverageMatrix matrix) {
    final Map<int, List<MatrixSection>> groups = {};
    for (final MatrixSection section in matrix.sections) {
      final List<MatrixSection> list = groups[section.teacherUserId] ?? [];
      list.add(section);
      groups[section.teacherUserId] = list;
    }
    return groups.values.toList();
  }

  // A teacher has marked their topics when every section is submitted.
  bool _submitted(List<MatrixSection> sections) {
    for (final MatrixSection section in sections) {
      if (!section.submitted) {
        return false;
      }
    }
    return true;
  }

  // True when the teacher submitted the topic as covered in every section.
  bool _coveredBy(MatrixTopic topic, List<MatrixSection> sections) {
    for (final MatrixSection section in sections) {
      final String? status =
          topic.statusBySection[section.teachingAssignmentId];
      if (!section.submitted || status != 'COVERED') {
        return false;
      }
    }
    return true;
  }

  // "yyyy-MM-dd HH:mm" from the server, shown as it is.
  String _due() {
    final String? due = widget.exam.dueAtLocal;
    if (due == null) {
      return 'No deadline yet';
    }
    return 'Due: $due';
  }

  @override
  Widget build(BuildContext context) {
    final CoverageMatrix? matrix = _matrix;
    if (matrix == null) {
      Widget content = const LoadingView();
      final String? failure = _error;
      if (failure != null) {
        content = ErrorState(message: failure, onRetry: _load);
      }
      return BottomSheetFrame(title: 'Course Details', children: [content]);
    }

    final List<List<MatrixSection>> groups = _byTeacher(matrix);
    final List<CourseTeacher> teachers = [];
    for (final List<MatrixSection> sections in groups) {
      teachers.add(
        CourseTeacher(
          sections.first.teacherName,
          submitted: _submitted(sections),
        ),
      );
    }
    final List<String> common = [];
    for (final OutlineTopic topic in matrix.commonTopics) {
      if (topic.parentId == null) {
        common.add(topic.title);
      }
    }
    final List<TopicCoverage> details = [];
    for (final MatrixTopic topic in matrix.topics) {
      if (topic.parentId != null) {
        continue;
      }
      final List<bool> covered = [];
      for (final List<MatrixSection> sections in groups) {
        covered.add(_coveredBy(topic, sections));
      }
      details.add(TopicCoverage(topic.title, covered));
    }
    final List<String> notes = [];
    if (matrix.scopeLocked) {
      notes.add('Common topics are locked: drafting has started.');
    }
    if (matrix.canStartDrafting) {
      notes.add('Everything is ready: the setter can start drafting.');
    }
    notes.addAll(matrix.blockers);

    return CourseDetailsSheet(
      courseCode: widget.exam.courseCode,
      courseTitle: widget.exam.courseTitle,
      dueLabel: _due(),
      examLine: '${widget.exam.examType} Exam • ${widget.exam.sessionName}',
      statusLabel: widget.statusLabel,
      statusTone: widget.statusTone,
      teachers: teachers,
      commonTopics: common,
      topicDetails: details,
      notes: notes,
      ready: matrix.canStartDrafting,
    );
  }
}
