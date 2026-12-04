import 'package:material_ui/material_ui.dart';

import '../../models/course_exam.dart';
import '../../models/exam_planning.dart';
import '../../services/api_exception.dart';
import '../../services/auth_service.dart';
import '../../services/planning_service.dart';
import '../../theme/app_dimensions.dart';
import '../../widgets/hod/clo_rule_list.dart';
import '../../widgets/shared/app_snack_bar.dart';
import '../../widgets/shared/app_text_field.dart';
import '../../widgets/shared/clo_multi_select.dart';
import '../../widgets/shared/confirm_dialog.dart';
import '../../widgets/shared/course_card.dart';
import '../../widgets/shared/filter_chips.dart';
import '../../widgets/shared/headers.dart';
import '../../widgets/shared/state_views.dart';
import '../../widgets/shared/status_badge.dart';

// "CLO Rules": the CLOs teachers proposed for an exam. "Approved" confirms
// them. "Request Changes" lets the HOD choose a different set; the API cannot
// send them back to the teacher.
class HodCloTab extends StatefulWidget {
  const HodCloTab({super.key, required this.auth});

  final AuthService auth;

  @override
  State<HodCloTab> createState() {
    return _HodCloTabState();
  }
}

class _HodCloTabState extends State<HodCloTab> {
  static const int _all = 0;
  static const int _approved = 1;
  static const int _pending = 2;

  late final PlanningService _planning;

  bool _loading = true;
  ApiException? _error;
  // Exams that have proposed or confirmed CLOs.
  List<CourseExam> _exams = [];

  String _search = '';
  int _filter = _all;

  int? _openExam;
  ExamPlanning? _details;
  String? _detailsError;
  bool _saving = false;

  @override
  void initState() {
    super.initState();
    _planning = PlanningService(client: widget.auth.client);
    _load();
  }

  Future<List<CourseExam>> _readExams() async {
    final List<CourseExam> exams = [];
    for (final CourseExam exam in await _planning.listExams()) {
      if (exam.proposalCount > 0 || exam.confirmedCloCount > 0) {
        exams.add(exam);
      }
    }
    return exams;
  }

  Future<void> _load() async {
    setState(() {
      _loading = true;
      _error = null;
    });
    try {
      final List<CourseExam> exams = await _readExams();
      if (!mounted) {
        return;
      }
      setState(() {
        _exams = exams;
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

  void _toggle(CourseExam exam) {
    if (_saving) {
      return;
    }
    if (_openExam == exam.courseExamId) {
      setState(() {
        _openExam = null;
      });
      return;
    }
    setState(() {
      _openExam = exam.courseExamId;
      _details = null;
    });
    _loadDetails(exam.courseExamId);
  }

  Future<void> _loadDetails(int examId) async {
    setState(() {
      _detailsError = null;
    });
    try {
      final ExamPlanning planning = await _planning.load(examId);
      if (!mounted || _openExam != examId) {
        return;
      }
      setState(() {
        _details = planning;
      });
    } on ApiException catch (error) {
      if (!mounted || _openExam != examId) {
        return;
      }
      setState(() {
        _detailsError = error.message;
      });
    }
  }

  // Returns null when it worked, or the message to show.
  Future<String?> _confirm(int examId, Set<int> cloIds) async {
    try {
      final ExamPlanning planning = await _planning.confirmClos(examId, cloIds);
      final List<CourseExam> exams = await _readExams();
      if (mounted) {
        setState(() {
          _exams = exams;
          _details = planning;
        });
      }
    } on ApiException catch (error) {
      return error.message;
    }
    return null;
  }

  Future<void> _approve(ExamPlanning planning) async {
    final Set<int> proposed = planning.preselectedIds;
    final bool done = await showConfirmDialog(
      context,
      ConfirmDialog(
        title: 'Approve these CLOs?',
        message:
            '${proposed.length} CLOs will be confirmed for the '
            '${planning.exam.examType} exam of ${planning.exam.courseCode}.',
        confirmLabel: 'Approve',
        onConfirm: (String comment) async {
          return _confirm(planning.exam.courseExamId, proposed);
        },
      ),
    );
    if (done && mounted) {
      showAppSnackBar(context, 'CLOs approved.');
    }
  }

  // "Request Changes": the HOD picks the CLOs and saves them.
  Future<void> _adjust(ExamPlanning planning) async {
    final List<CloOption> options = [];
    for (final ExamClo clo in planning.clos) {
      options.add(CloOption(clo.cloId, clo.code, clo.statement));
    }
    final Set<int> before = planning.preselectedIds;
    final Set<int>? chosen = await showCloPicker(
      context,
      options: options,
      selected: before,
    );
    if (chosen == null || !mounted) {
      return;
    }
    // Closing the picker without a change must not approve anything.
    if (chosen.length == before.length && chosen.containsAll(before)) {
      return;
    }
    if (chosen.isEmpty) {
      showAppSnackBar(context, 'Select at least one CLO.', isError: true);
      return;
    }
    setState(() {
      _saving = true;
    });
    final String? problem = await _confirm(planning.exam.courseExamId, chosen);
    if (!mounted) {
      return;
    }
    setState(() {
      _saving = false;
    });
    if (problem == null) {
      showAppSnackBar(context, 'CLOs saved.');
    } else {
      showAppSnackBar(context, problem, isError: true);
    }
  }

  Widget _examContent(CourseExam exam) {
    final String? failure = _detailsError;
    if (failure != null) {
      return ErrorState(
        message: failure,
        onRetry: () {
          _loadDetails(exam.courseExamId);
        },
      );
    }
    final ExamPlanning? planning = _details;
    if (planning == null) {
      return const LoadingView();
    }
    final List<CloOption> shown = [];
    final List<String> names = [];
    for (final ExamClo clo in planning.clos) {
      if (clo.preselected) {
        shown.add(CloOption(clo.cloId, clo.code, clo.statement));
      }
      for (final String name in clo.proposedBy) {
        if (!names.contains(name)) {
          names.add(name);
        }
      }
    }
    final bool locked = planning.exam.scopeLocked;
    VoidCallback? approve;
    if (planning.confirmedIds.isEmpty && shown.isNotEmpty) {
      approve = () {
        _approve(planning);
      };
    }
    String note =
        '"Request Changes" lets you choose and save the CLOs yourself. '
        'Nothing is sent back to the teacher.';
    if (names.isNotEmpty) {
      note = 'Proposed by ${names.join(', ')}. $note';
    }
    if (locked) {
      note = 'CLOs are locked: drafting has started.';
    }
    VoidCallback? change = () {
      _adjust(planning);
    };
    if (_saving) {
      change = null;
    }
    return CloRuleList(
      clos: shown,
      showActions: !locked,
      busy: _saving,
      note: note,
      onApprove: approve,
      onRequestChanges: change,
    );
  }

  Widget _examCard(CourseExam exam) {
    final bool expanded = _openExam == exam.courseExamId;
    String badge = 'Pending for approval';
    StatusTone tone = StatusTone.warning;
    if (exam.confirmedCloCount > 0) {
      badge = 'Approved';
      tone = StatusTone.success;
    }
    Widget? content;
    if (expanded) {
      content = _examContent(exam);
    }
    return CourseCard(
      code: '${exam.courseCode} · ${exam.examType} Term',
      title: exam.courseTitle,
      badgeLabel: badge,
      badgeTone: tone,
      detailLabel: 'Setter',
      detail: exam.setterName ?? 'Not assigned',
      expanded: expanded,
      actions: content,
      onTap: () {
        _toggle(exam);
      },
    );
  }

  List<CourseExam> _visibleExams() {
    final String text = _search.trim().toLowerCase();
    final List<CourseExam> visible = [];
    for (final CourseExam exam in _exams) {
      final bool approved = exam.confirmedCloCount > 0;
      if (_filter == _approved && !approved) {
        continue;
      }
      if (_filter == _pending && approved) {
        continue;
      }
      final String words =
          '${exam.courseCode} ${exam.courseTitle} ${exam.setterName ?? ''}';
      if (text.isNotEmpty && !words.toLowerCase().contains(text)) {
        continue;
      }
      visible.add(exam);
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
    int approved = 0;
    for (final CourseExam exam in _exams) {
      if (exam.confirmedCloCount > 0) {
        approved++;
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
          FilterOption('All', count: _exams.length),
          FilterOption('Approved', count: approved),
          FilterOption('Pending', count: _exams.length - approved),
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
    final List<CourseExam> visible = _visibleExams();
    if (_exams.isEmpty) {
      list.add(
        const EmptyState(
          title: 'No CLOs to review',
          message:
              'Exams appear here when teachers propose CLOs. You can also '
              'choose CLOs on the Assign tab.',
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
    for (final CourseExam exam in visible) {
      list.add(_examCard(exam));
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
        const ScreenHeader(title: 'CLO Rules', showLogo: true),
        Expanded(child: _content()),
      ],
    );
  }
}
