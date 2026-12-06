import 'package:material_ui/material_ui.dart';

import '../../models/course_exam.dart';
import '../../models/similarity.dart';
import '../../models/submission.dart';
import '../../models/workspace.dart';
import '../../services/api_exception.dart';
import '../../services/archive_service.dart';
import '../../services/auth_service.dart';
import '../../services/similarity_service.dart';
import '../../services/submission_service.dart';
import '../../services/teacher_service.dart';
import '../../services/workspace_service.dart';
import '../../theme/app_dimensions.dart';
import '../../widgets/shared/app_banner.dart';
import '../../widgets/shared/app_dropdown.dart';
import '../../widgets/shared/app_snack_bar.dart';
import '../../widgets/shared/bottom_sheet_frame.dart';
import '../../widgets/shared/circle_icon_button.dart';
import '../../widgets/shared/confirm_dialog.dart';
import '../../widgets/shared/footer_bar.dart';
import '../../widgets/shared/headers.dart';
import '../../widgets/shared/overflow_menu.dart';
import '../../widgets/shared/question_content.dart';
import '../../widgets/shared/result_dialog.dart';
import '../../widgets/shared/state_views.dart';
import '../../widgets/shared/status_badge.dart';
import '../../widgets/teacher/question_card.dart';
import '../../widgets/teacher/question_chip_strip.dart';
import '../../widgets/teacher/remove_question_sheet.dart';
import '../../widgets/teacher/total_marks_bar.dart';
import '../../widgets/teacher/workspace_card.dart';
import 'archive_panels.dart';
import 'draft_preview_screen.dart';
import 'paste_preview_screen.dart';
import 'question_editor_screen.dart';
import 'question_view.dart';
import 'similarity_panel.dart';
import 'submission_panel.dart';
import 'teacher_details_panel.dart';
import 'workspace_trash_screen.dart';

// "Paper Workspace": the one common paper of a course exam. The setter builds
// it; other course teachers add Extra Questions.
class WorkspaceScreen extends StatefulWidget {
  const WorkspaceScreen({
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
  State<WorkspaceScreen> createState() {
    return _WorkspaceScreenState();
  }
}

class _WorkspaceScreenState extends State<WorkspaceScreen> {
  static const int _paper = 0;
  static const String _main = 'MAIN';
  static const String _extra = 'EXTRA';

  late final WorkspaceService _service;
  late final ImageStore _images;
  late final ArchiveService _archive;
  late final SimilarityService _similarity;
  // Questions copied from a past paper, waiting for Paste.
  CopiedQuestions? _copied;
  // The best past match of a question, from the latest check of this draft.
  Map<int, QuestionMatch> _matches = {};
  final TextEditingController _marks = TextEditingController();

  bool _loading = true;
  bool _busy = false;
  String? _error;
  // Null while there is no draft yet.
  Workspace? _workspace;
  // Why drafting could not start.
  List<String> _blockers = [];

  int _tab = _paper;
  // The shown question of each tab.
  final List<int> _selected = [0, 0];
  // An empty "how would you like to create this question?" slot is open.
  bool _newSlot = false;
  // The teacher picked in the "Assign" or "Change" list.
  int? _teacher;

  @override
  void initState() {
    super.initState();
    _service = WorkspaceService(client: widget.auth.client);
    _images = ImageStore(_service);
    _archive = ArchiveService(client: widget.auth.client);
    _similarity = SimilarityService(client: widget.auth.client);
    _load();
  }

  @override
  void dispose() {
    _marks.dispose();
    super.dispose();
  }

  bool get _isSetter {
    return widget.exam.setterUserId == widget.auth.session.info?.userId;
  }

  Future<void> _load() async {
    setState(() {
      _loading = true;
      _error = null;
    });
    try {
      final int? paperId = widget.exam.paperId;
      if (paperId != null) {
        final int? versionId = await _service.latestVersionId(paperId);
        if (versionId != null) {
          final Workspace workspace = await _service.load(versionId);
          _showMyAssignment(workspace);
          _show(workspace);
        }
      }
      if (mounted) {
        setState(() {
          _loading = false;
        });
      }
    } on ApiException catch (error) {
      if (mounted) {
        setState(() {
          _loading = false;
          _error = error.message;
        });
      }
    }
  }

  void _show(Workspace workspace) {
    if (!mounted) {
      return;
    }
    setState(() {
      _workspace = workspace;
      _marks.text = marksText(workspace.requiredMarks);
    });
    _loadImages();
    _loadSimilarity(workspace.paperVersionId);
  }

  // The notes disappear by themselves once the draft changes, because the
  // earlier check is then out of date.
  Future<void> _loadSimilarity(int versionId) async {
    try {
      final SimilarityReport? report = await _similarity.latest(versionId);
      final Map<int, QuestionMatch> best = {};
      if (report != null) {
        for (final QuestionMatch match in report.matches) {
          best.putIfAbsent(match.currentItemId, () {
            return match;
          });
        }
      }
      if (mounted) {
        setState(() {
          _matches = best;
        });
      }
    } on ApiException {
      // The notes are extra information; the workspace works without them.
    }
  }

  // The assigned teacher starts on their own question.
  void _showMyAssignment(Workspace workspace) {
    final List<PaperPosition> positions = workspace.fullPaper();
    for (int index = positions.length - 1; index >= 0; index--) {
      if (positions[index].assignment?.isMine ?? false) {
        _selected[_paper] = index;
      }
    }
  }

  Future<void> _reload() async {
    final Workspace? workspace = _workspace;
    if (workspace == null) {
      return;
    }
    try {
      _show(await _service.load(workspace.paperVersionId));
    } on ApiException catch (error) {
      if (mounted) {
        showAppSnackBar(context, error.message, isError: true);
      }
    }
  }

  List<WorkspaceItem> _items(Workspace workspace) {
    if (_tab == _paper) {
      return workspace.mainItems;
    }
    return workspace.extraItems;
  }

  // The numbered places of the open tab.
  List<PaperPosition> _positions(Workspace workspace) {
    if (_tab == _paper) {
      return workspace.fullPaper();
    }
    final List<PaperPosition> positions = [];
    for (final WorkspaceItem item in workspace.extraItems) {
      positions.add(PaperPosition(item: item));
    }
    return positions;
  }

  // The number of chips, including the empty slot.
  int _count(Workspace workspace) {
    int count = _positions(workspace).length;
    if (_tab == _paper && _newSlot) {
      count = count + 1;
    }
    return count;
  }

  int _index(Workspace workspace) {
    final int last = _count(workspace) - 1;
    if (_selected[_tab] <= last) {
      return _selected[_tab];
    }
    if (last < 0) {
      return 0;
    }
    return last;
  }

  WorkspaceItem? _shown(Workspace workspace) {
    final List<PaperPosition> positions = _positions(workspace);
    final int index = _index(workspace);
    if (index < positions.length) {
      return positions[index].item;
    }
    return null;
  }

  Future<void> _loadImages() async {
    final Workspace? workspace = _workspace;
    if (workspace == null) {
      return;
    }
    final WorkspaceItem? item = _shown(workspace);
    if (item == null) {
      return;
    }
    final bool added = await _images.load(item.attachments);
    if (added && mounted) {
      setState(() {});
    }
  }

  void _select(int index) {
    setState(() {
      _selected[_tab] = index;
      _teacher = null;
    });
    _loadImages();
  }

  // Runs one change, then reads the draft again. A refused change (for
  // example because someone else changed the draft) shows why.
  Future<bool> _change(Future<void> Function(Workspace latest) action) async {
    final Workspace? workspace = _workspace;
    if (!mounted || workspace == null || _busy) {
      return false;
    }
    setState(() {
      _busy = true;
    });
    bool done = true;
    try {
      await action(workspace);
    } on ApiException catch (error) {
      done = false;
      if (mounted) {
        showAppSnackBar(context, error.message, isError: true);
      }
    }
    await _reload();
    if (mounted) {
      setState(() {
        _busy = false;
      });
    }
    return done;
  }

  Future<void> _startDrafting() async {
    final int? paperId = widget.exam.paperId;
    if (paperId == null || _busy) {
      return;
    }
    final bool sure = await showConfirmDialog(
      context,
      ConfirmDialog(
        title: 'Start drafting?',
        message:
            'This locks the common topics and CLOs of this exam. Teachers can '
            'no longer change their covered topics.',
        confirmLabel: 'Start',
        onConfirm: (String comment) async {
          return null;
        },
      ),
    );
    if (!sure || !mounted) {
      return;
    }
    setState(() {
      _busy = true;
      _blockers = [];
    });
    try {
      final int versionId = await _service.startDrafting(paperId);
      _show(await _service.load(versionId));
    } on ApiException catch (error) {
      final List<String> reasons = [];
      for (final String detail in error.details) {
        reasons.add(detail.replaceFirst('Drafting: ', ''));
      }
      if (reasons.isEmpty) {
        reasons.add(error.message);
      }
      if (mounted) {
        setState(() {
          _blockers = reasons;
        });
      }
    }
    if (mounted) {
      setState(() {
        _busy = false;
      });
    }
  }

  // ---------- Question actions ----------

  Future<void> _openEditor(
    WorkspaceItem? item,
    String placement, {
    int? assignmentId,
  }) async {
    final Workspace? workspace = _workspace;
    if (workspace == null || _busy) {
      return;
    }
    final EditorOutcome? outcome = await Navigator.push<EditorOutcome>(
      context,
      MaterialPageRoute<EditorOutcome>(
        builder: (BuildContext pageContext) {
          return QuestionEditorScreen(
            auth: widget.auth,
            service: _service,
            workspace: workspace,
            item: item,
            placement: placement,
            assignmentId: assignmentId,
          );
        },
      ),
    );
    if (!mounted) {
      return;
    }
    // Part of a save may have reached the server even when the editor was
    // cancelled afterwards.
    await _reload();
    final Workspace? latest = _workspace;
    if (!mounted || latest == null || outcome == null) {
      return;
    }
    if (outcome.remove) {
      if (item != null) {
        await _remove(item);
      }
      return;
    }
    setState(() {
      if (item == null && placement == _main && assignmentId == null) {
        _newSlot = false;
      }
      final List<PaperPosition> positions = _positions(latest);
      for (int index = 0; index < positions.length; index++) {
        if (positions[index].item?.paperItemId == outcome.savedItemId) {
          _selected[_tab] = index;
        }
      }
    });
    _loadImages();
    showAppSnackBar(context, 'Question saved.');
  }

  Future<void> _moveTo(
    int paperItemId,
    String placement,
    String message,
    String back,
  ) async {
    final bool done = await _change((Workspace latest) async {
      await _service.move(
        latest.paperVersionId,
        paperItemId,
        placement,
        latest.rowVersion,
      );
    });
    if (!done || !mounted) {
      return;
    }
    showAppSnackBar(
      context,
      message,
      onUndo: () {
        _change((Workspace latest) async {
          await _service.move(
            latest.paperVersionId,
            paperItemId,
            back,
            latest.rowVersion,
          );
        });
      },
    );
  }

  Future<void> _moveToTrash(int paperItemId) async {
    final bool done = await _change((Workspace latest) async {
      await _service.trash(
        latest.paperVersionId,
        paperItemId,
        latest.rowVersion,
      );
    });
    if (!done || !mounted) {
      return;
    }
    showAppSnackBar(
      context,
      'Question moved to Trash.',
      onUndo: () {
        _change((Workspace latest) async {
          await _service.restore(
            latest.paperVersionId,
            paperItemId,
            latest.rowVersion,
          );
        });
      },
    );
  }

  Future<void> _remove(WorkspaceItem item) async {
    if (item.placement == _extra) {
      final bool sure = await showConfirmDialog(
        context,
        ConfirmDialog(
          title: 'Delete extra question?',
          message: 'It moves to Trash, where you can restore it.',
          confirmLabel: 'Delete',
          destructive: true,
          onConfirm: (String comment) async {
            return null;
          },
        ),
      );
      if (sure && mounted) {
        await _moveToTrash(item.paperItemId);
      }
      return;
    }
    final Workspace? workspace = _workspace;
    if (workspace == null) {
      return;
    }
    int number = 1;
    final List<PaperPosition> positions = workspace.fullPaper();
    for (int index = 0; index < positions.length; index++) {
      if (positions[index].item?.paperItemId == item.paperItemId) {
        number = index + 1;
      }
    }
    final RemoveChoice? choice = await showAppSheet<RemoveChoice>(
      context,
      RemoveQuestionSheet(numberLabel: 'Q$number'),
    );
    if (choice == null || !mounted) {
      return;
    }
    if (choice == RemoveChoice.moveToExtras) {
      await _moveTo(item.paperItemId, _extra, 'Moved to Extras.', _main);
    } else {
      await _moveToTrash(item.paperItemId);
    }
  }

  Future<void> _reorder(int from, int to) async {
    String placement = _main;
    if (_tab != _paper) {
      placement = _extra;
    }
    final bool done = await _change((Workspace latest) async {
      final List<int> ids = [];
      for (final WorkspaceItem item in _items(latest)) {
        ids.add(item.paperItemId);
      }
      final int moved = ids.removeAt(from);
      ids.insert(to, moved);
      await _service.reorder(
        latest.paperVersionId,
        placement,
        ids,
        latest.rowVersion,
      );
    });
    if (done && mounted) {
      _select(to);
    }
  }

  // ---------- Assigning ----------

  String _teacherName(Workspace workspace, int userId) {
    for (final AssignableTeacher teacher in workspace.assignableTeachers) {
      if (teacher.userId == userId) {
        return teacher.fullName;
      }
    }
    return 'the teacher';
  }

  // The other teachers of the course, leaving out the one already assigned.
  List<DropdownOption<int>> _teacherOptions(Workspace workspace, int? without) {
    final List<DropdownOption<int>> options = [];
    for (final AssignableTeacher teacher in workspace.assignableTeachers) {
      if (teacher.userId != without) {
        options.add(DropdownOption<int>(teacher.userId, teacher.fullName));
      }
    }
    return options;
  }

  // The picked teacher, only while still offered by this list.
  int? _picked(List<DropdownOption<int>> options) {
    for (final DropdownOption<int> option in options) {
      if (option.value == _teacher) {
        return _teacher;
      }
    }
    return null;
  }

  // A new assignment (assignmentId null) or another teacher for an open one.
  Future<void> _assign(int? assignmentId, int teacherUserId) async {
    final Workspace? workspace = _workspace;
    if (workspace == null) {
      return;
    }
    final String name = _teacherName(workspace, teacherUserId);
    int? saved;
    final bool done = await _change((Workspace latest) async {
      saved = await _service.assign(
        latest.paperVersionId,
        assignmentId,
        teacherUserId,
        latest.rowVersion,
      );
    });
    final Workspace? latest = _workspace;
    if (!done || !mounted || latest == null) {
      return;
    }
    setState(() {
      _teacher = null;
      if (assignmentId == null) {
        _newSlot = false;
      }
      final List<PaperPosition> positions = latest.fullPaper();
      for (int index = 0; index < positions.length; index++) {
        if (positions[index].assignment?.assignmentId == saved) {
          _selected[_paper] = index;
        }
      }
    });
    showAppSnackBar(context, 'Question assigned to $name.');
  }

  Future<void> _cancelAssignment(QuestionAssignment assignment) async {
    final bool sure = await showConfirmDialog(
      context,
      ConfirmDialog(
        title: 'Remove assigned question?',
        message:
            '${assignment.teacherName} will no longer be asked to write it.',
        confirmLabel: 'Remove',
        destructive: true,
        onConfirm: (String comment) async {
          return null;
        },
      ),
    );
    if (!sure || !mounted) {
      return;
    }
    await _change((Workspace latest) async {
      await _service.cancelAssignment(
        latest.paperVersionId,
        assignment.assignmentId,
        latest.rowVersion,
      );
    });
  }

  Widget _newSlotCard(Workspace workspace, String number) {
    final List<DropdownOption<int>> options = _teacherOptions(workspace, null);
    String? note;
    if (!workspace.assignmentsAvailable) {
      note = 'Assigning is not set up on this server yet.';
    } else if (options.isEmpty) {
      note = 'No other teacher teaches this course.';
    }
    final int? picked = _picked(options);
    ValueChanged<int?>? choose;
    if (note == null) {
      choose = (int? value) {
        setState(() {
          _teacher = value;
        });
      };
    }
    VoidCallback? assign;
    if (note == null && picked != null) {
      assign = () {
        _assign(null, picked);
      };
    }
    return NewQuestionCard(
      numberLabel: number,
      teachers: options,
      selectedTeacherId: picked,
      onTeacherChanged: choose,
      onAssign: assign,
      assignNote: note,
      onCreate: () {
        _openEditor(null, _main);
      },
      onDiscard: () {
        setState(() {
          _newSlot = false;
          _teacher = null;
        });
      },
    );
  }

  Widget _assignedCard(
    Workspace workspace,
    String number,
    QuestionAssignment assignment,
  ) {
    final bool setter = workspace.isSetter && workspace.isEditable;
    final List<DropdownOption<int>> options = _teacherOptions(
      workspace,
      assignment.teacherUserId,
    );
    final int? picked = _picked(options);
    ValueChanged<int?>? choose;
    VoidCallback? change;
    VoidCallback? discard;
    String? note;
    if (setter) {
      choose = (int? value) {
        setState(() {
          _teacher = value;
        });
      };
      if (picked != null) {
        change = () {
          _assign(assignment.assignmentId, picked);
        };
      }
      discard = () {
        _cancelAssignment(assignment);
      };
      if (options.isEmpty) {
        note = 'No other teacher to change to.';
      }
    }
    VoidCallback? write;
    if (assignment.isMine && workspace.isEditable) {
      write = () {
        _openEditor(null, _main, assignmentId: assignment.assignmentId);
      };
    }
    return AssignedQuestionCard(
      numberLabel: number,
      teacherName: assignment.teacherName,
      teachers: options,
      selectedTeacherId: picked,
      onTeacherChanged: choose,
      onChange: change,
      onDiscard: discard,
      onWrite: write,
      note: note,
    );
  }

  // ---------- Past papers ----------

  Future<void> _copyFromArchive(Workspace workspace) async {
    final CopiedQuestions? copied = await showAppSheet<CopiedQuestions>(
      context,
      ArchiveSourcesPanel(
        service: _archive,
        versionId: workspace.paperVersionId,
        courseTitle: widget.exam.courseTitle,
        canCopy: workspace.isSetter && workspace.isEditable,
      ),
    );
    if (copied == null || !mounted) {
      return;
    }
    setState(() {
      _copied = copied;
    });
    showAppSnackBar(
      context,
      '${copied.questions.length} question(s) copied. Tap Paste to review.',
    );
  }

  Future<void> _pasteCopied() async {
    final CopiedQuestions? copied = _copied;
    final Workspace? workspace = _workspace;
    if (workspace == null || _busy) {
      return;
    }
    if (copied == null) {
      showAppSnackBar(
        context,
        'Nothing copied yet. Tap Copy to choose from past papers.',
      );
      return;
    }
    // The "copied" message would cover the Paste button of the preview.
    ScaffoldMessenger.of(context).hideCurrentSnackBar();
    final bool? pasted = await Navigator.push<bool>(
      context,
      MaterialPageRoute<bool>(
        builder: (BuildContext pageContext) {
          return PastePreviewScreen(
            archive: _archive,
            drafts: _service,
            workspace: workspace,
            copied: copied,
          );
        },
      ),
    );
    if (!mounted) {
      return;
    }
    await _reload();
    if (!mounted || pasted != true) {
      return;
    }
    setState(() {
      _copied = null;
      _tab = _paper;
    });
    showAppSnackBar(context, 'Pasted into the Full Paper.');
  }

  void _openMatch(Workspace workspace, QuestionMatch match) {
    showAppSheet<CopiedQuestions>(
      context,
      ArchivePaperPanel(
        service: _archive,
        versionId: workspace.paperVersionId,
        sourceVersionId: match.sourceVersionId,
        courseTitle: widget.exam.courseTitle,
        canCopy: false,
      ),
    );
  }

  // ---------- Submission ----------

  Future<void> _openSimilarity(Workspace workspace) async {
    // Questions are shown by position, not by their stored sort order.
    final Map<int, int> numbers = {};
    for (int index = 0; index < workspace.mainItems.length; index++) {
      numbers[workspace.mainItems[index].paperItemId] = index + 1;
    }
    await showAppSheet<void>(
      context,
      SimilarityPanel(
        similarity: _similarity,
        archive: _archive,
        teacher: TeacherService(client: widget.auth.client),
        exam: widget.exam,
        versionId: workspace.paperVersionId,
        numbers: numbers,
      ),
    );
    if (mounted) {
      await _loadSimilarity(workspace.paperVersionId);
    }
  }

  // "4 Dec 2026".
  String _today() {
    const List<String> months = [
      'Jan',
      'Feb',
      'Mar',
      'Apr',
      'May',
      'Jun',
      'Jul',
      'Aug',
      'Sep',
      'Oct',
      'Nov',
      'Dec',
    ];
    final DateTime now = DateTime.now();
    return '${now.day} ${months[now.month - 1]} ${now.year}';
  }

  Future<void> _decide(Workspace workspace) async {
    final SubmissionResult? result = await showAppSheet<SubmissionResult>(
      context,
      SubmissionPanel(
        submissions: SubmissionService(client: widget.auth.client),
        drafts: _service,
        versionId: workspace.paperVersionId,
        onSimilarity: () {
          _openSimilarity(workspace);
        },
      ),
    );
    if (!mounted) {
      return;
    }
    await _reload();
    if (!mounted || result == null) {
      return;
    }
    setState(() {
      _newSlot = false;
      _copied = null;
    });
    final bool? home = await showDialog<bool>(
      context: context,
      barrierDismissible: false,
      builder: (BuildContext dialogContext) {
        return ResultDialog(
          title: 'Paper Submitted!',
          message:
              '${widget.exam.courseCode} ${widget.exam.courseTitle}\n'
              '${widget.exam.examType} Exam · ${widget.exam.sessionName}',
          rows: [
            const SummaryRow(
              'Status',
              'Submitted for Review',
              badgeTone: StatusTone.warning,
            ),
            SummaryRow(
              'Submitted by',
              widget.auth.session.info?.fullName ?? '',
            ),
            SummaryRow('Submitted on', _today()),
          ],
          footnote: 'The Director will review and provide feedback.',
          secondaryLabel: 'Back to Paper Workspace',
          onSecondary: () {
            Navigator.pop(dialogContext, false);
          },
          primaryLabel: 'Go to Dashboard',
          onPrimary: () {
            Navigator.pop(dialogContext, true);
          },
        );
      },
    );
    if ((home ?? false) && mounted) {
      Navigator.pop(context);
    }
  }

  // ---------- Header ----------

  void _openDetails() {
    showAppSheet<void>(
      context,
      TeacherDetailsPanel(
        auth: widget.auth,
        exam: widget.exam,
        statusLabel: widget.statusLabel,
        statusTone: widget.statusTone,
      ),
    );
  }

  Future<void> _openMenu() async {
    final String? choice = await showOverflowMenu(context, const [
      MenuOption(
        value: 'wishlist',
        label: 'Wishlist',
        icon: Icons.favorite_border,
      ),
      MenuOption(
        value: 'preview',
        label: 'Preview',
        icon: Icons.visibility_outlined,
      ),
      MenuOption(value: 'trash', label: 'Trash', icon: Icons.delete_outline),
    ]);
    if (choice == null || !mounted) {
      return;
    }
    final Workspace? workspace = _workspace;
    if (choice == 'wishlist') {
      showAppSnackBar(context, 'Wishlist is not available yet.');
    } else if (workspace == null) {
      showAppSnackBar(context, 'There is no draft yet.');
    } else if (choice == 'preview') {
      await Navigator.push<void>(
        context,
        MaterialPageRoute<void>(
          builder: (BuildContext pageContext) {
            return DraftPreviewScreen(
              service: _service,
              workspace: workspace,
              exam: widget.exam,
            );
          },
        ),
      );
    } else {
      await Navigator.push<void>(
        context,
        MaterialPageRoute<void>(
          builder: (BuildContext pageContext) {
            return WorkspaceTrashScreen(
              service: _service,
              versionId: workspace.paperVersionId,
            );
          },
        ),
      );
      await _reload();
    }
  }

  // ---------- Page ----------

  List<Widget> _noDraft() {
    if (widget.exam.paperId == null) {
      return const [
        EmptyState(
          title: 'Setter not assigned',
          message: 'The HOD has not assigned a setter for this paper yet.',
        ),
      ];
    }
    if (!_isSetter) {
      return const [
        EmptyState(
          title: 'No draft yet',
          message: 'The setter has not started drafting this paper.',
        ),
      ];
    }
    final List<Widget> list = [];
    for (final String reason in _blockers) {
      list.add(AppBanner(message: reason, tone: BannerTone.caution));
      list.add(const SizedBox(height: AppSpacing.xs));
    }
    list.add(
      EmptyState(
        icon: Icons.edit_note,
        title: 'No draft yet',
        message:
            'Start drafting when every section has submitted its topics. This '
            'locks the common topics.',
        actionLabel: 'Start drafting',
        onAction: _startDrafting,
      ),
    );
    return list;
  }

  Widget _body(Workspace workspace) {
    final List<PaperPosition> positions = _positions(workspace);
    final int index = _index(workspace);
    final bool setter = workspace.isSetter && workspace.isEditable;
    if (_tab == _paper && _newSlot && index == positions.length) {
      return _newSlotCard(workspace, 'Q${index + 1}');
    }
    if (index < positions.length) {
      final QuestionAssignment? assignment = positions[index].assignment;
      if (assignment != null) {
        return _assignedCard(workspace, 'Q${index + 1}', assignment);
      }
    }
    final WorkspaceItem? item = _shown(workspace);
    if (item == null) {
      if (_tab != _paper) {
        return const EmptyState(
          title: 'No extra questions',
          message:
              'Extra questions are not counted in the paper total or Preview.',
        );
      }
      String message = "Press '+' icon to add question.";
      if (!setter) {
        message = 'The setter has not added a question yet.';
      }
      return EmptyState(title: 'No questions yet', message: message);
    }
    String number = 'Q${index + 1}';
    if (_tab != _paper) {
      number = 'Extra ${index + 1}';
    }
    VoidCallback? edit;
    if (item.canEdit) {
      edit = () {
        _openEditor(item, item.placement);
      };
    }
    VoidCallback? delete;
    VoidCallback? toPaper;
    if (setter) {
      delete = () {
        _remove(item);
      };
      if (item.placement == _extra) {
        toPaper = () {
          _moveTo(item.paperItemId, _main, 'Moved to Paper.', _extra);
        };
      }
    }
    QuestionContent content = questionContent(item);
    final QuestionMatch? match = _matches[item.paperItemId];
    if (match != null) {
      content = content.withSimilarity(match.note, () {
        _openMatch(workspace, match);
      });
    }
    return QuestionCard(
      numberLabel: number,
      content: content,
      author: item.authorName,
      media: _images.view(item),
      onEdit: edit,
      onDelete: delete,
      onMoveToPaper: toPaper,
    );
  }

  List<Widget> _draft(Workspace workspace) {
    final List<WorkspaceItem> items = _items(workspace);
    final List<PaperPosition> positions = _positions(workspace);
    final int waiting = positions.length - items.length;
    final int count = _count(workspace);
    final int index = _index(workspace);
    final List<Widget> list = [];
    String? readOnly;
    if (!workspace.isEditable) {
      readOnly = 'This paper can be read but not changed now.';
    } else if (!workspace.isSetter) {
      readOnly =
          'You can add Extra Questions. The setter decides what goes into the '
          'paper.';
    }
    for (final QuestionAssignment assignment in workspace.assignments) {
      if (assignment.isMine) {
        readOnly =
            'A question in the Full Paper is assigned to you. You can also add '
            'Extra Questions.';
      }
    }
    if (readOnly != null) {
      list.add(AppBanner(message: readOnly, tone: BannerTone.info));
      list.add(const SizedBox(height: AppSpacing.md));
    }
    VoidCallback? paste;
    if (workspace.isSetter && workspace.isEditable) {
      paste = _pasteCopied;
    }
    list.add(
      TotalMarksBar(
        controller: _marks,
        onSet: null,
        onPaste: paste,
        onCopy: () {
          _copyFromArchive(workspace);
        },
        note: 'The HOD sets the total when planning the exam.',
      ),
    );
    list.add(const SizedBox(height: AppSpacing.md));

    String summary =
        '${items.length} questions · ${marksText(workspace.mainMarks)}/'
        '${marksText(workspace.requiredMarks)} marks';
    if (waiting > 0) {
      summary = '$summary · $waiting assigned';
    }
    String prefix = 'Q';
    if (_tab != _paper) {
      summary = '${items.length} extra questions · not counted in the total';
      prefix = 'E';
    }
    final List<String> labels = [];
    for (int position = 0; position < count; position++) {
      labels.add('$prefix${position + 1}');
    }

    VoidCallback? add;
    if (workspace.isEditable) {
      // With an empty slot already open, "+" goes back to it.
      if (_tab == _paper && workspace.isSetter) {
        add = () {
          setState(() {
            _newSlot = true;
            _selected[_paper] = positions.length;
            _teacher = null;
          });
        };
      } else if (_tab != _paper && workspace.isContributor) {
        add = () {
          _openEditor(null, _extra);
        };
      }
    }
    final bool slotOpen = _tab == _paper && _newSlot;
    void Function(int from, int to)? move;
    // Assigned places keep their number, so dragging waits until they are
    // written or removed.
    if (workspace.isEditable &&
        workspace.isSetter &&
        !slotOpen &&
        waiting == 0) {
      move = _reorder;
    }

    Widget? pager;
    if (count > 1) {
      VoidCallback? previous;
      if (index > 0) {
        previous = () {
          _select(index - 1);
        };
      }
      VoidCallback? next;
      if (index < count - 1) {
        next = () {
          _select(index + 1);
        };
      }
      pager = QuestionPager(
        label: 'Question ${index + 1} of $count',
        onPrevious: previous,
        onNext: next,
      );
    }

    list.add(
      WorkspaceCard(
        tabIndex: _tab,
        onTab: (int tab) {
          setState(() {
            _tab = tab;
            _teacher = null;
          });
          _loadImages();
        },
        summary: summary,
        strip: QuestionChipStrip(
          labels: labels,
          selectedIndex: index,
          onSelected: _select,
          onMove: move,
          onAdd: add,
        ),
        pager: pager,
        child: _body(workspace),
      ),
    );
    return list;
  }

  @override
  Widget build(BuildContext context) {
    final Workspace? workspace = _workspace;
    List<Widget> list = const [LoadingView()];
    if (!_loading) {
      final String? failure = _error;
      if (failure != null) {
        list = [ErrorState(message: failure, onRetry: _load)];
      } else if (workspace == null) {
        list = _noDraft();
      } else {
        list = _draft(workspace);
      }
    }
    final List<Widget> column = [
      ScreenHeader(
        title: 'Paper Workspace',
        subtitle: widget.exam.courseTitle,
        onBack: () {
          Navigator.pop(context);
        },
        actions: [
          CircleIconButton(
            icon: Icons.info_outline,
            tooltip: 'Course details',
            onPressed: _openDetails,
          ),
          CircleIconButton(
            icon: Icons.more_horiz,
            tooltip: 'More options',
            onPressed: _openMenu,
          ),
        ],
      ),
    ];
    if (_busy) {
      column.add(const LinearProgressIndicator());
    }
    column.add(
      Expanded(
        child: ListView(
          padding: const EdgeInsets.all(AppSpacing.screen),
          children: list,
        ),
      ),
    );
    if (workspace != null && workspace.isSetter && workspace.isEditable) {
      column.add(
        FooterBar(
          label: 'Proceed to Decision',
          onPressed: () {
            _decide(workspace);
          },
        ),
      );
    }
    return Scaffold(
      body: SafeArea(child: Column(children: column)),
    );
  }
}
