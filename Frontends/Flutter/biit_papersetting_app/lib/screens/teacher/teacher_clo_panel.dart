import 'package:material_ui/material_ui.dart';

import '../../models/course_exam.dart';
import '../../models/exam_planning.dart';
import '../../services/api_exception.dart';
import '../../services/auth_service.dart';
import '../../services/teacher_service.dart';
import '../../widgets/shared/bottom_sheet_frame.dart';
import '../../widgets/shared/clo_multi_select.dart';
import '../../widgets/shared/state_views.dart';
import '../../widgets/teacher/clo_manager_sheet.dart';

// Loads the CLOs of a course and saves the teacher's edits and proposal.
class TeacherCloPanel extends StatefulWidget {
  const TeacherCloPanel({super.key, required this.auth, required this.exam});

  final AuthService auth;
  final CourseExam exam;

  @override
  State<TeacherCloPanel> createState() {
    return _TeacherCloPanelState();
  }
}

class _TeacherCloPanelState extends State<TeacherCloPanel> {
  late final TeacherService _teacher;
  // What the sheet was opened with; edits are found by comparing with it.
  ExamPlanning? _loaded;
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
      final ExamPlanning loaded = await _teacher.loadClos(
        widget.exam.courseExamId,
      );
      if (mounted) {
        setState(() {
          _loaded = loaded;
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

  Set<int> _proposedIds(ExamPlanning planning) {
    final Set<int> ids = {};
    for (final ExamClo clo in planning.clos) {
      if (clo.proposedByMe) {
        ids.add(clo.cloId);
      }
    }
    return ids;
  }

  ExamClo? _byId(ExamPlanning planning, int cloId) {
    for (final ExamClo clo in planning.clos) {
      if (clo.cloId == cloId) {
        return clo;
      }
    }
    return null;
  }

  ExamClo? _byCode(ExamPlanning planning, String code) {
    for (final ExamClo clo in planning.clos) {
      if (clo.code.toLowerCase() == code.toLowerCase()) {
        return clo;
      }
    }
    return null;
  }

  // Saves new CLOs, then changed wording, then the proposal. Returns null when
  // everything worked, or the message to show. Saving again after a failure
  // skips what the server already has.
  Future<String?> _save(List<CloOption> clos, Set<int> ticked) async {
    final ExamPlanning? loaded = _loaded;
    if (loaded == null) {
      return 'The CLOs are still loading.';
    }
    final bool locked = loaded.exam.scopeLocked;
    if (!locked && ticked.isEmpty && _proposedIds(loaded).isNotEmpty) {
      return 'Tick at least one CLO. A proposal cannot be empty.';
    }
    final int examId = widget.exam.courseExamId;
    try {
      ExamPlanning server = await _teacher.loadClos(examId);
      final Set<int> proposal = {};
      for (final CloOption clo in clos) {
        int id = clo.id;
        if (id < 0) {
          // New in this sheet, unless an earlier try already added it.
          ExamClo? added = _byCode(server, clo.code);
          if (added == null || added.statement != clo.statement) {
            server = await _teacher.addClo(examId, clo.code, clo.statement);
            added = _byCode(server, clo.code);
          }
          if (added == null) {
            return '${clo.code} was not saved. Try again.';
          }
          id = added.cloId;
        } else {
          final ExamClo? before = _byId(loaded, id);
          final ExamClo? now = _byId(server, id);
          final bool edited =
              before != null &&
              (before.code != clo.code || before.statement != clo.statement);
          final bool saved =
              now != null &&
              now.code == clo.code &&
              now.statement == clo.statement;
          if (edited && !saved) {
            await _teacher.updateClo(id, clo.code, clo.statement);
          }
        }
        if (ticked.contains(clo.id)) {
          proposal.add(id);
        }
      }
      final Set<int> current = _proposedIds(server);
      final bool changed =
          proposal.length != current.length || !proposal.containsAll(current);
      if (!locked && proposal.isNotEmpty && changed) {
        await _teacher.proposeClos(examId, proposal);
      }
    } on ApiException catch (error) {
      return error.message;
    }
    return null;
  }

  @override
  Widget build(BuildContext context) {
    final ExamPlanning? loaded = _loaded;
    if (loaded == null) {
      Widget content = const LoadingView();
      final String? failure = _error;
      if (failure != null) {
        content = ErrorState(message: failure, onRetry: _load);
      }
      return BottomSheetFrame(
        title: 'Manage CLOs',
        subtitle: widget.exam.courseTitle,
        children: [content],
      );
    }
    final List<CloOption> options = [];
    for (final ExamClo clo in loaded.clos) {
      options.add(CloOption(clo.cloId, clo.code, clo.statement));
    }
    return CloManagerSheet(
      courseTitle: widget.exam.courseTitle,
      clos: options,
      proposed: _proposedIds(loaded),
      proposalLocked: loaded.exam.scopeLocked,
      confirmed: loaded.confirmedIds,
      onSave: _save,
    );
  }
}
