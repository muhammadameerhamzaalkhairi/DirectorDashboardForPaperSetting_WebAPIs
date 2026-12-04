import 'package:material_ui/material_ui.dart';

import '../../models/course_exam.dart';
import '../../models/exam_planning.dart';
import '../../services/api_exception.dart';
import '../../services/auth_service.dart';
import '../../services/planning_service.dart';
import '../../theme/app_dimensions.dart';
import '../../widgets/hod/plan_exam_dialog.dart';
import '../../widgets/hod/setter_assignment_form.dart';
import '../../widgets/shared/app_dropdown.dart';
import '../../widgets/shared/app_snack_bar.dart';
import '../../widgets/shared/app_text_field.dart';
import '../../widgets/shared/clo_multi_select.dart';
import '../../widgets/shared/course_card.dart';
import '../../widgets/shared/filter_chips.dart';
import '../../widgets/shared/headers.dart';
import '../../widgets/shared/state_views.dart';
import '../../widgets/shared/status_badge.dart';

// "Assign Paper": the HOD chooses the setter and the CLOs of each course exam.
class HodAssignTab extends StatefulWidget {
  const HodAssignTab({super.key, required this.auth});

  final AuthService auth;

  @override
  State<HodAssignTab> createState() {
    return _HodAssignTabState();
  }
}

class _HodAssignTabState extends State<HodAssignTab> {
  static const int _all = 0;
  static const int _assigned = 1;
  static const int _pending = 2;

  static const String _mid = 'Mid';
  static const String _final = 'Final';

  late final PlanningService _planning;

  bool _loading = true;
  ApiException? _error;
  List<CourseGroup> _courses = [];

  String _search = '';
  int _filter = _all;

  // The expanded course and what was loaded for it, by course exam id.
  int? _openCourse;
  bool _detailsLoading = false;
  String? _detailsError;
  final Map<int, ExamPlanning> _details = {};
  // The choices shown in the form.
  final Map<int, int?> _teachers = {};
  final Map<int, Set<int>> _clos = {};
  bool _saving = false;
  String? _saveError;

  @override
  void initState() {
    super.initState();
    _planning = PlanningService(client: widget.auth.client);
    _load();
  }

  Future<void> _load() async {
    setState(() {
      _loading = true;
      _error = null;
    });
    try {
      final List<CourseExam> exams = await _planning.listExams();
      if (!mounted) {
        return;
      }
      setState(() {
        _courses = CourseGroup.from(exams);
        _loading = false;
      });
    } on ApiException catch (error) {
      if (!mounted) {
        return;
      }
      setState(() {
        _error = error;
        _loading = false;
      });
    }
  }

  // Reads the list again without hiding the page, so badges stay correct.
  Future<void> _refreshList() async {
    try {
      final List<CourseExam> exams = await _planning.listExams();
      if (mounted) {
        setState(() {
          _courses = CourseGroup.from(exams);
        });
      }
    } on ApiException {
      // The old list stays; "Refresh" happens when the tab is opened again.
    }
  }

  void _toggle(CourseGroup course) {
    if (_saving) {
      return;
    }
    if (_openCourse == course.offeringId) {
      setState(() {
        _openCourse = null;
      });
      return;
    }
    setState(() {
      _openCourse = course.offeringId;
      _saveError = null;
    });
    _loadDetails(course.offeringId);
  }

  CourseGroup? _course(int offeringId) {
    for (final CourseGroup course in _courses) {
      if (course.offeringId == offeringId) {
        return course;
      }
    }
    return null;
  }

  // Loads setter choices and CLOs of every planned exam of one course.
  // With keepChoices, exams already loaded keep their unsaved choices.
  Future<void> _loadDetails(int offeringId, {bool keepChoices = false}) async {
    final CourseGroup? course = _course(offeringId);
    if (course == null) {
      return;
    }
    setState(() {
      _detailsLoading = true;
      _detailsError = null;
    });
    try {
      final List<ExamPlanning> loaded = [];
      for (final CourseExam exam in course.planned) {
        if (keepChoices && _details.containsKey(exam.courseExamId)) {
          continue;
        }
        loaded.add(await _planning.load(exam.courseExamId));
      }
      // Another card may have been opened while waiting.
      if (!mounted || _openCourse != offeringId) {
        return;
      }
      setState(() {
        for (final ExamPlanning planning in loaded) {
          _remember(planning);
        }
        _detailsLoading = false;
      });
    } on ApiException catch (error) {
      if (!mounted || _openCourse != offeringId) {
        return;
      }
      setState(() {
        _detailsError = error.message;
        _detailsLoading = false;
      });
    }
  }

  // Stores one exam's data and fills the form from it.
  void _remember(ExamPlanning planning) {
    final int id = planning.exam.courseExamId;
    _details[id] = planning;
    // Without a setter the suggested (Section A) teacher is preselected.
    _teachers[id] = planning.exam.setterUserId ?? planning.defaultSetterUserId;
    _clos[id] = planning.preselectedIds;
  }

  bool _sameIds(Set<int> first, Set<int> second) {
    return first.length == second.length && first.containsAll(second);
  }

  bool _teacherChanged(ExamPlanning planning) {
    final int? chosen = _teachers[planning.exam.courseExamId];
    return !planning.exam.setterLocked &&
        chosen != null &&
        chosen != planning.exam.setterUserId;
  }

  bool _closChanged(ExamPlanning planning) {
    final Set<int> chosen = _clos[planning.exam.courseExamId] ?? {};
    return !planning.exam.scopeLocked &&
        chosen.isNotEmpty &&
        !_sameIds(chosen, planning.confirmedIds);
  }

  // Saves what differs from the server, exam by exam.
  Future<void> _save(CourseGroup course) async {
    if (_saving) {
      return;
    }
    setState(() {
      _saving = true;
      _saveError = null;
    });
    String? problem;
    for (final CourseExam exam in course.planned) {
      final ExamPlanning? planning = _details[exam.courseExamId];
      if (planning == null) {
        continue;
      }
      // Read the choices before a save replaces them with the server's.
      final bool newTeacher = _teacherChanged(planning);
      final bool newClos = _closChanged(planning);
      final int? teacher = _teachers[exam.courseExamId];
      final Set<int> clos = Set<int>.of(_clos[exam.courseExamId] ?? {});
      try {
        if (newTeacher && teacher != null) {
          await _planning.assignSetter(exam.courseExamId, teacher);
        }
        if (newClos) {
          await _planning.confirmClos(exam.courseExamId, clos);
        }
      } on ApiException catch (error) {
        problem = '${exam.examType} Term: ${error.message}';
        break;
      }
    }
    if (!mounted) {
      return;
    }
    // Show what is really saved now, also after a failure.
    await _refreshList();
    if (!mounted) {
      return;
    }
    await _loadDetails(course.offeringId);
    if (!mounted) {
      return;
    }
    setState(() {
      _saving = false;
      _saveError = problem;
    });
    if (problem == null) {
      showAppSnackBar(context, 'Assignment saved.');
    }
  }

  Future<void> _plan(CourseGroup course, String examType) async {
    bool refused = false;
    final bool? planned = await showDialog<bool>(
      context: context,
      barrierDismissible: false,
      builder: (BuildContext dialogContext) {
        return PlanExamDialog(
          title: 'Plan $examType exam, ${course.courseCode}',
          onSave: (int marks, int minutes) async {
            try {
              await _planning.planExam(
                course.offeringId,
                examType,
                marks,
                minutes,
              );
            } on ApiException catch (error) {
              refused = true;
              return error.message;
            }
            return null;
          },
        );
      },
    );
    // After a refusal the exam may have been planned on another device.
    if ((planned != true && !refused) || !mounted) {
      return;
    }
    await _refreshList();
    if (mounted) {
      // The group was rebuilt, so the new exam is loaded from the fresh one.
      await _loadDetails(course.offeringId, keepChoices: true);
    }
  }

  // ---------- Page parts ----------

  ExamAssignment _assignment(
    CourseGroup course,
    String examType,
    CourseExam? exam,
  ) {
    final String label = '$examType Term';
    if (exam == null) {
      return ExamAssignment(
        examLabel: label,
        teachers: const [],
        teacherId: null,
        clos: const [],
        cloIds: const {},
        onPlan: () {
          _plan(course, examType);
        },
      );
    }
    final ExamPlanning planning = _details[exam.courseExamId]!;
    final List<DropdownOption<int>> teachers = [];
    bool setterListed = false;
    for (final SetterChoice choice in planning.setterChoices) {
      teachers.add(DropdownOption(choice.teacherUserId, choice.fullName));
      if (choice.teacherUserId == planning.exam.setterUserId) {
        setterListed = true;
      }
    }
    // The current setter must stay visible even if no longer a choice.
    final int? setter = planning.exam.setterUserId;
    if (setter != null && !setterListed) {
      teachers.add(DropdownOption(setter, planning.exam.setterName ?? ''));
    }
    final List<CloOption> clos = [];
    for (final ExamClo clo in planning.clos) {
      clos.add(CloOption(clo.cloId, clo.code, clo.statement));
    }
    return ExamAssignment(
      examLabel: label,
      teachers: teachers,
      teacherId: _teachers[exam.courseExamId],
      clos: clos,
      cloIds: _clos[exam.courseExamId] ?? {},
      teacherLocked: planning.exam.setterLocked,
      closLocked: planning.exam.scopeLocked,
    );
  }

  // What the expanded card shows under the course name.
  Widget _courseContent(CourseGroup course) {
    final String? failure = _detailsError;
    if (failure != null) {
      return ErrorState(
        message: failure,
        onRetry: () {
          _loadDetails(course.offeringId);
        },
      );
    }
    bool ready = !_detailsLoading;
    for (final CourseExam exam in course.planned) {
      if (!_details.containsKey(exam.courseExamId)) {
        ready = false;
      }
    }
    if (!ready) {
      return const LoadingView();
    }

    // Row 0 is Mid, row 1 is Final.
    final List<CourseExam?> exams = [course.mid, course.finalExam];
    bool changed = false;
    for (final CourseExam exam in course.planned) {
      final ExamPlanning planning = _details[exam.courseExamId]!;
      if (_teacherChanged(planning) || _closChanged(planning)) {
        changed = true;
      }
    }
    VoidCallback? save;
    if (changed) {
      save = () {
        _save(course);
      };
    }
    return SetterAssignmentForm(
      exams: [
        _assignment(course, _mid, course.mid),
        _assignment(course, _final, course.finalExam),
      ],
      busy: _saving,
      errorMessage: _saveError,
      onTeacherChanged: (int index, int? teacherId) {
        final CourseExam? exam = exams[index];
        if (exam != null) {
          setState(() {
            _teachers[exam.courseExamId] = teacherId;
          });
        }
      },
      onClosChanged: (int index, Set<int> cloIds) {
        final CourseExam? exam = exams[index];
        if (exam != null) {
          setState(() {
            _clos[exam.courseExamId] = cloIds;
          });
        }
      },
      onSave: save,
    );
  }

  // "Midterm: Name · Finalterm: Name"
  String? _setterLine(CourseGroup course) {
    final List<String> parts = [];
    final String? mid = course.mid?.setterName;
    if (mid != null) {
      parts.add('Midterm: $mid');
    }
    final String? second = course.finalExam?.setterName;
    if (second != null) {
      parts.add('Finalterm: $second');
    }
    if (parts.isEmpty) {
      return null;
    }
    return parts.join(' · ');
  }

  Widget _courseCard(CourseGroup course) {
    final bool expanded = _openCourse == course.offeringId;
    String badge = 'Pending Assignment';
    StatusTone tone = StatusTone.warning;
    if (course.assigned) {
      badge = 'Assigned';
      tone = StatusTone.success;
    }
    Widget? content;
    if (expanded) {
      content = _courseContent(course);
    }
    return CourseCard(
      code: course.courseCode,
      title: course.courseTitle,
      badgeLabel: badge,
      badgeTone: tone,
      detail: _setterLine(course),
      expanded: expanded,
      actions: content,
      onTap: () {
        _toggle(course);
      },
    );
  }

  List<CourseGroup> _visibleCourses() {
    final String text = _search.trim().toLowerCase();
    final List<CourseGroup> visible = [];
    for (final CourseGroup course in _courses) {
      if (_filter == _assigned && !course.assigned) {
        continue;
      }
      if (_filter == _pending && course.assigned) {
        continue;
      }
      final String words =
          '${course.courseCode} ${course.courseTitle} '
          '${_setterLine(course) ?? ''}';
      if (text.isNotEmpty && !words.toLowerCase().contains(text)) {
        continue;
      }
      visible.add(course);
    }
    return visible;
  }

  Widget _content() {
    if (_loading) {
      return const LoadingView();
    }
    final ApiException? error = _error;
    if (error != null) {
      return Center(
        child: ErrorState(
          message: error.message,
          offline: error.statusCode == 0,
          onRetry: _load,
        ),
      );
    }
    int assigned = 0;
    for (final CourseGroup course in _courses) {
      if (course.assigned) {
        assigned++;
      }
    }
    final List<Widget> list = [
      AppSearchField(
        hint: 'Search by course name or teacher...',
        onChanged: (String value) {
          setState(() {
            _search = value;
          });
        },
      ),
      const SizedBox(height: AppSpacing.lg),
      FilterChipBar(
        options: [
          FilterOption('All', count: _courses.length),
          FilterOption('Assigned', count: assigned),
          FilterOption('Pending', count: _courses.length - assigned),
        ],
        selectedIndex: _filter,
        onSelected: (int index) {
          setState(() {
            _filter = index;
          });
        },
      ),
      const SizedBox(height: AppSpacing.lg),
    ];
    final List<CourseGroup> visible = _visibleCourses();
    if (_courses.isEmpty) {
      list.add(
        const EmptyState(
          title: 'No courses to assign',
          message:
              'Courses appear here when your department has exams planned for '
              'the current session.',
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
      list.add(_courseCard(course));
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
        const ScreenHeader(title: 'Assign Paper', showLogo: true),
        Expanded(child: _content()),
      ],
    );
  }
}
