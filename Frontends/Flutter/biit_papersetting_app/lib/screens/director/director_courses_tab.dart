import 'package:material_ui/material_ui.dart';

import '../../models/course_exam.dart';
import '../../models/coverage.dart';
import '../../services/api_exception.dart';
import '../../services/auth_service.dart';
import '../../services/planning_service.dart';
import '../../services/teacher_service.dart';
import '../../theme/app_dimensions.dart';
import '../../widgets/director/course_teachers_card.dart';
import '../../widgets/shared/app_text_field.dart';
import '../../widgets/shared/filter_chips.dart';
import '../../widgets/shared/headers.dart';
import '../../widgets/shared/state_views.dart';

// "Courses" of the Director and Acting Director: each course of the current
// session with its teachers (read when the card is opened).
class DirectorCoursesTab extends StatefulWidget {
  const DirectorCoursesTab({super.key, required this.auth});

  final AuthService auth;

  @override
  State<DirectorCoursesTab> createState() {
    return _DirectorCoursesTabState();
  }
}

class _DirectorCoursesTabState extends State<DirectorCoursesTab> {
  late final PlanningService _planning;
  late final TeacherService _teacher;

  bool _loading = true;
  String? _error;
  List<CourseGroup> _courses = [];
  // Department code of each course, by offering.
  final Map<int, String> _departments = {};
  // Teacher names by offering, filled when a card is opened.
  final Map<int, List<String>> _teachers = {};

  String _search = '';
  // 0 is "All"; the others follow the department list.
  int _filter = 0;
  int? _expanded;

  @override
  void initState() {
    super.initState();
    _planning = PlanningService(client: widget.auth.client);
    _teacher = TeacherService(client: widget.auth.client);
    _load();
  }

  Future<void> _load() async {
    setState(() {
      _loading = true;
      _error = null;
    });
    try {
      final List<CourseExam> exams = await _planning.listExams();
      final List<CourseGroup> courses = CourseGroup.from(exams);
      _departments.clear();
      for (final CourseExam exam in exams) {
        _departments[exam.offeringId] = exam.departmentCode;
      }
      if (mounted) {
        setState(() {
          _courses = courses;
          _loading = false;
        });
      }
    } on ApiException catch (error) {
      if (mounted) {
        setState(() {
          _error = error.message;
          _loading = false;
        });
      }
    }
  }

  Future<void> _toggle(CourseGroup course) async {
    if (_expanded == course.offeringId) {
      setState(() {
        _expanded = null;
      });
      return;
    }
    setState(() {
      _expanded = course.offeringId;
    });
    if (_teachers.containsKey(course.offeringId) || course.planned.isEmpty) {
      return;
    }
    try {
      final CoverageMatrix matrix = await _teacher.loadMatrix(
        course.planned.first.courseExamId,
      );
      final List<String> names = [];
      for (final MatrixSection section in matrix.sections) {
        if (!names.contains(section.teacherName)) {
          names.add(section.teacherName);
        }
      }
      if (mounted) {
        setState(() {
          _teachers[course.offeringId] = names;
        });
      }
    } on ApiException catch (error) {
      if (mounted) {
        setState(() {
          _expanded = null;
          _error = error.message;
        });
      }
    }
  }

  List<String> _departmentCodes() {
    final List<String> codes = [];
    for (final String code in _departments.values) {
      if (!codes.contains(code)) {
        codes.add(code);
      }
    }
    codes.sort();
    return codes;
  }

  List<CourseGroup> _visible(List<String> codes) {
    final String text = _search.trim().toLowerCase();
    final List<CourseGroup> visible = [];
    for (final CourseGroup course in _courses) {
      if (_filter > 0 &&
          _departments[course.offeringId] != codes[_filter - 1]) {
        continue;
      }
      final String words = '${course.courseCode} ${course.courseTitle}';
      if (text.isNotEmpty && !words.toLowerCase().contains(text)) {
        continue;
      }
      visible.add(course);
    }
    return visible;
  }

  Widget _body() {
    final String? failure = _error;
    if (failure != null) {
      return ErrorState(message: failure, onRetry: _load);
    }
    if (_loading) {
      return const LoadingView();
    }
    final List<String> codes = _departmentCodes();
    final List<FilterOption> options = [
      FilterOption('All', count: _courses.length),
    ];
    for (final String code in codes) {
      options.add(FilterOption('$code Department'));
    }
    final List<CourseGroup> visible = _visible(codes);
    final List<Widget> list = [
      AppSearchField(
        hint: 'Search courses by name or code...',
        onChanged: (String value) {
          setState(() {
            _search = value;
          });
        },
      ),
      const SizedBox(height: AppSpacing.lg),
      FilterChipBar(
        options: options,
        selectedIndex: _filter,
        onSelected: (int index) {
          setState(() {
            _filter = index;
          });
        },
      ),
      const SizedBox(height: AppSpacing.lg),
      Text('${visible.length} courses shown'),
      const SizedBox(height: AppSpacing.md),
    ];
    if (_courses.isEmpty) {
      list.add(
        const EmptyState(
          title: 'No courses yet',
          message: 'Courses of the current session appear here.',
        ),
      );
    } else if (visible.isEmpty) {
      list.add(
        const EmptyState(
          icon: Icons.search_off,
          title: 'No matching courses',
          message: 'Change the search or choose another filter.',
        ),
      );
    }
    for (final CourseGroup course in visible) {
      final List<String>? names = _teachers[course.offeringId];
      list.add(
        CourseTeachersCard(
          code: course.courseCode,
          title: course.courseTitle,
          teacherCount: names?.length,
          expanded: _expanded == course.offeringId,
          teachers: names ?? const [],
          onToggle: () {
            _toggle(course);
          },
        ),
      );
    }
    return ListView.builder(
      padding: const EdgeInsets.all(AppSpacing.screen),
      itemCount: list.length,
      itemBuilder: (BuildContext itemContext, int index) {
        return list[index];
      },
    );
  }

  @override
  Widget build(BuildContext context) {
    return Column(
      children: [
        const ScreenHeader(title: 'Courses', showLogo: true),
        Expanded(child: _body()),
      ],
    );
  }
}
