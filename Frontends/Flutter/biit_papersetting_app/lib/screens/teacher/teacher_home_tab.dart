import 'dart:typed_data';

import 'package:material_ui/material_ui.dart';

import '../../models/course_exam.dart';
import '../../models/current_exam.dart';
import '../../models/review.dart';
import '../../models/user_profile.dart';
import '../../services/api_exception.dart';
import '../../services/auth_service.dart';
import '../../services/dashboard_service.dart';
import '../../services/delegation_service.dart';
import '../../services/planning_service.dart';
import '../../services/profile_service.dart';
import '../../theme/app_dimensions.dart';
import '../../widgets/shared/app_snack_bar.dart';
import '../../widgets/shared/bottom_sheet_frame.dart';
import '../../widgets/shared/card_action_row.dart';
import '../../widgets/shared/course_card.dart';
import '../../widgets/shared/filter_chips.dart';
import '../../widgets/shared/headers.dart';
import '../../widgets/shared/overflow_menu.dart';
import '../../widgets/shared/session_hero_card.dart';
import '../../widgets/shared/state_views.dart';
import '../../widgets/shared/status_badge.dart';
import '../../models/app_notification.dart';
import '../shared/account_actions.dart';
import '../shared/notifications_screen.dart';
import '../director/director_home_screen.dart';
import '../shared/approved_pdf_screen.dart';
import 'teacher_clo_panel.dart';
import 'teacher_coverage_panel.dart';
import 'teacher_details_panel.dart';
import 'workspace_screen.dart';

// What a course asks of the signed-in teacher.
class TeacherCourseState {
  const TeacherCourseState(this.label, this.tone);

  final String label;
  final StatusTone tone;

  static const String createPaper = 'Create a Paper';
  static const String changesRequired = 'Changes Required';

  static TeacherCourseState of(CourseExam exam, int? userId) {
    final String? status = exam.paperStatus;
    if (status == 'SUBMITTED' || status == 'HOD_REVIEWED') {
      return const TeacherCourseState('Submitted', StatusTone.info);
    }
    if (status == 'APPROVED' || status == 'RECEIVED' || status == 'ARCHIVED') {
      return const TeacherCourseState('Approved', StatusTone.success);
    }
    if (exam.setterUserId == null) {
      return const TeacherCourseState(
        'Setter not assigned',
        StatusTone.neutral,
      );
    }
    // Only the setter creates or corrects the paper.
    if (exam.setterUserId != userId) {
      return const TeacherCourseState('Questions to add', StatusTone.info);
    }
    if (status == 'CHANGES_REQUESTED') {
      return const TeacherCourseState(changesRequired, StatusTone.warning);
    }
    return const TeacherCourseState(createPaper, StatusTone.success);
  }
}

// Teacher home: the current exam and the courses the teacher takes part in.
class TeacherHomeTab extends StatefulWidget {
  const TeacherHomeTab({
    super.key,
    required this.auth,
    required this.onOpenProfile,
  });

  final AuthService auth;
  final VoidCallback onOpenProfile;

  @override
  State<TeacherHomeTab> createState() {
    return _TeacherHomeTabState();
  }
}

class _TeacherHomeTabState extends State<TeacherHomeTab> {
  static const int _all = 0;
  static const int _create = 1;
  static const int _changes = 2;

  late final DashboardService _dashboard;
  late final ProfileService _profiles;
  late final PlanningService _planning;

  bool _loading = true;
  ApiException? _error;

  UserProfile? _profile;
  Uint8List? _photoBytes;
  CurrentExam? _exam;
  // Only the exams of the current exam cycle.
  List<CourseExam> _exams = [];
  int _unread = 0;
  // True while a handover gives this teacher the Director's authority.
  bool _acting = false;

  int _filter = _all;
  int? _expandedExamId;

  @override
  void initState() {
    super.initState();
    _dashboard = DashboardService(client: widget.auth.client);
    // The bell turns red at once when a notification arrives.
    widget.auth.live.addReceivedListener(_onLive);
    widget.auth.live.addReconnectedListener(_refreshUnread);
    _profiles = ProfileService(client: widget.auth.client);
    _planning = PlanningService(client: widget.auth.client);
    _load();
  }

  Future<List<CourseExam>> _currentExams() async {
    final List<CourseExam> current = [];
    for (final CourseExam exam in await _planning.listExams()) {
      if (exam.isCurrentExam) {
        current.add(exam);
      }
    }
    return current;
  }

  // Whether a handover currently gives this teacher Director authority. A
  // failed check only hides the Acting Director button.
  Future<bool> _hasHandover() async {
    try {
      final Delegation? active = await DelegationService(
        client: widget.auth.client,
      ).activeForMe();
      return active != null;
    } on ApiException {
      return false;
    }
  }

  // The Acting Director pages; EXIT comes back here and reads the list again.
  Future<void> _openActing() async {
    await Navigator.of(context).push(
      MaterialPageRoute<void>(
        builder: (BuildContext pageContext) {
          return DirectorHomeScreen(
            auth: widget.auth,
            acting: true,
            onExit: () {
              Navigator.pop(pageContext);
            },
          );
        },
      ),
    );
    if (mounted) {
      await _load();
    }
  }

  @override
  void dispose() {
    widget.auth.live.removeReceivedListener(_onLive);
    widget.auth.live.removeReconnectedListener(_refreshUnread);
    super.dispose();
  }

  void _onLive(AppNotification item) {
    if (mounted) {
      setState(() {
        _unread = _unread + 1;
      });
    }
  }

  // After a reconnect the server count is the truth: messages may have come
  // while the connection was down.
  Future<void> _refreshUnread() async {
    try {
      final int unread = await _dashboard.unreadNotifications();
      if (mounted) {
        setState(() {
          _unread = unread;
        });
      }
    } on ApiException {
      // The next full load tries again.
    }
  }

  Future<void> _openNotifications() async {
    await openNotifications(Navigator.of(context), widget.auth);
    await _refreshUnread();
  }

  Future<void> _load() async {
    setState(() {
      _loading = true;
      _error = null;
    });
    try {
      final UserProfile profile = await _profiles.load();
      final Uint8List? photo = await _profiles.loadPhoto(profile);
      final CurrentExam exam = await _dashboard.currentExam();
      final List<CourseExam> exams = await _currentExams();
      final int unread = await _dashboard.unreadNotifications();
      final bool acting = await _hasHandover();
      if (!mounted) {
        return;
      }
      setState(() {
        _profile = profile;
        _photoBytes = photo;
        _exam = exam;
        _exams = exams;
        _unread = unread;
        _acting = acting;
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

  // Reads the courses again without hiding the page.
  Future<void> _refreshExams() async {
    try {
      final List<CourseExam> exams = await _currentExams();
      if (mounted) {
        setState(() {
          _exams = exams;
        });
      }
    } on ApiException {
      // The old list stays until the page is opened again.
    }
  }

  Future<void> _openMenu() async {
    await openHomeMenu(
      context,
      widget.auth,
      onProfile: widget.onOpenProfile,
      onRefresh: _load,
      extras: const [
        MenuOption(
          value: 'wishlist',
          label: 'Wishlist',
          icon: Icons.favorite_border,
        ),
        MenuOption(value: 'trash', label: 'Trash', icon: Icons.delete_outline),
      ],
      onExtra: (String choice) {
        String message = 'Open a paper workspace to see its Trash.';
        if (choice == 'wishlist') {
          message = 'Wishlist is not available yet.';
        }
        showAppSnackBar(context, message);
      },
    );
  }

  Future<void> _openWorkspace(CourseExam exam) async {
    final TeacherCourseState state = TeacherCourseState.of(
      exam,
      widget.auth.session.info?.userId,
    );
    await Navigator.push<void>(
      context,
      MaterialPageRoute<void>(
        builder: (BuildContext pageContext) {
          return WorkspaceScreen(
            auth: widget.auth,
            exam: exam,
            statusLabel: state.label,
            statusTone: state.tone,
          );
        },
      ),
    );
    if (mounted) {
      await _refreshExams();
    }
  }

  Future<void> _openClos(CourseExam exam) async {
    final bool? saved = await showAppSheet<bool>(
      context,
      TeacherCloPanel(auth: widget.auth, exam: exam),
    );
    if (!mounted) {
      return;
    }
    if (saved == true) {
      showAppSnackBar(context, 'CLO changes saved.');
    }
    // A failed save may still have stored part of the changes.
    await _refreshExams();
  }

  Future<void> _openTopics(CourseExam exam) async {
    final bool? saved = await showAppSheet<bool>(
      context,
      TeacherCoveragePanel(auth: widget.auth, exam: exam),
    );
    if (!mounted) {
      return;
    }
    if (saved == true) {
      showAppSnackBar(context, 'Topics submitted.');
    }
    await _refreshExams();
  }

  void _openDetails(CourseExam exam) {
    final TeacherCourseState state = TeacherCourseState.of(
      exam,
      widget.auth.session.info?.userId,
    );
    showAppSheet<void>(
      context,
      TeacherDetailsPanel(
        auth: widget.auth,
        exam: exam,
        statusLabel: state.label,
        statusTone: state.tone,
      ),
    );
  }

  List<CourseExam> _matching(int filter) {
    final int? userId = widget.auth.session.info?.userId;
    final List<CourseExam> matching = [];
    for (final CourseExam exam in _exams) {
      final String label = TeacherCourseState.of(exam, userId).label;
      if (filter == _create && label != TeacherCourseState.createPaper) {
        continue;
      }
      if (filter == _changes && label != TeacherCourseState.changesRequired) {
        continue;
      }
      matching.add(exam);
    }
    return matching;
  }

  void _openPdf(int paperId, String courseCode) {
    Navigator.of(context).push(
      MaterialPageRoute<void>(
        builder: (BuildContext pageContext) {
          return ApprovedPdfScreen(
            auth: widget.auth,
            paperId: paperId,
            courseCode: courseCode,
          );
        },
      ),
    );
  }

  Widget _examCard(CourseExam exam) {
    final TeacherCourseState state = TeacherCourseState.of(
      exam,
      widget.auth.session.info?.userId,
    );
    final bool expanded = _expandedExamId == exam.courseExamId;
    final List<CardAction> actions = [
      CardAction('CLO', () {
        _openClos(exam);
      }),
      CardAction('Topics', () {
        _openTopics(exam);
      }),
      CardAction('Workspace', () {
        _openWorkspace(exam);
      }, icon: Icons.arrow_forward),
    ];
    // Only the setter may open the approved PDF.
    final int? paperId = exam.paperId;
    if (state.label == 'Approved' &&
        paperId != null &&
        exam.setterUserId == widget.auth.session.info?.userId) {
      actions.insert(
        0,
        CardAction('View PDF', () {
          _openPdf(paperId, exam.courseCode);
        }),
      );
    }
    return CourseCard(
      code: exam.courseCode,
      title: exam.courseTitle,
      badgeLabel: state.label,
      badgeTone: state.tone,
      expanded: expanded,
      actions: CardActionRow(
        onInfo: () {
          _openDetails(exam);
        },
        actions: actions,
      ),
      onTap: () {
        setState(() {
          if (expanded) {
            _expandedExamId = null;
          } else {
            _expandedExamId = exam.courseExamId;
          }
        });
      },
    );
  }

  @override
  Widget build(BuildContext context) {
    if (_loading) {
      return const LoadingView();
    }
    final ApiException? error = _error;
    final UserProfile? profile = _profile;
    if (error != null || profile == null) {
      return Center(
        child: ErrorState(
          message: error?.message ?? 'The page could not be loaded.',
          offline: error?.statusCode == 0,
          onRetry: _load,
        ),
      );
    }

    ImageProvider? photo;
    final Uint8List? bytes = _photoBytes;
    if (bytes != null) {
      photo = MemoryImage(bytes);
    }

    VoidCallback? heroAction;
    if (_acting) {
      heroAction = _openActing;
    }
    final List<Widget> list = [
      SessionHeroCard(sessionLabel: _exam?.label, onOpenDirector: heroAction),
      const SizedBox(height: AppSpacing.screen),
      FilterChipBar(
        options: [
          FilterOption('All', count: _exams.length),
          FilterOption('Create a Paper', count: _matching(_create).length),
          FilterOption('Changes Required', count: _matching(_changes).length),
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

    final List<CourseExam> visible = _matching(_filter);
    if (_exams.isEmpty) {
      list.add(
        const EmptyState(
          title: 'No courses this exam',
          message:
              'Courses appear here when you teach one with an exam in the '
              'current session.',
        ),
      );
    } else if (visible.isEmpty) {
      list.add(
        const EmptyState(
          icon: Icons.search_off,
          title: 'Nothing here',
          message: 'No course is in this state. Choose another filter.',
        ),
      );
    }
    for (final CourseExam exam in visible) {
      list.add(_examCard(exam));
    }

    return Column(
      children: [
        UserHeader(
          name: profile.fullName,
          role: profile.designation ?? 'Faculty',
          photo: photo,
          hasUnread: _unread > 0,
          onNotifications: _openNotifications,
          onMore: _openMenu,
        ),
        Expanded(
          child: ListView.builder(
            padding: const EdgeInsets.all(AppSpacing.screen),
            itemCount: list.length,
            itemBuilder: (BuildContext itemContext, int index) {
              return list[index];
            },
          ),
        ),
      ],
    );
  }
}
