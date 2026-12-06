import 'dart:typed_data';

import 'package:material_ui/material_ui.dart';

import '../../models/course_exam.dart';
import '../../models/current_exam.dart';
import '../../models/review.dart';
import '../../models/user_profile.dart';
import '../../services/api_exception.dart';
import '../../services/auth_service.dart';
import '../../services/dashboard_service.dart';
import '../../services/planning_service.dart';
import '../../services/profile_service.dart';
import '../../services/review_service.dart';
import '../../theme/app_dimensions.dart';
import '../../widgets/shared/app_snack_bar.dart';
import '../../widgets/shared/app_text_field.dart';
import '../../widgets/shared/bottom_sheet_frame.dart';
import '../../widgets/shared/card_action_row.dart';
import '../../widgets/shared/course_card.dart';
import '../../widgets/shared/filter_chips.dart';
import '../../widgets/shared/headers.dart';
import '../../widgets/shared/session_hero_card.dart';
import '../../widgets/shared/state_views.dart';
import '../../widgets/shared/status_badge.dart';
import '../../models/app_notification.dart';
import '../shared/account_actions.dart';
import '../shared/notifications_screen.dart';
import '../shared/approved_pdf_screen.dart';
import '../teacher/teacher_details_panel.dart';
import 'review_panel.dart';

// One course line of the dashboard.
class _PaperRow {
  _PaperRow({
    required this.code,
    required this.title,
    required this.status,
    required this.setterName,
    this.exam,
    this.queueItem,
  });

  final String code;
  final String title;
  // The paper status such as SUBMITTED, APPROVED or null before drafting.
  final String? status;
  final String? setterName;
  // Missing for an Acting Director, who only sees the review queue.
  final CourseExam? exam;
  final ReviewQueueItem? queueItem;
}

// Director and Acting Director home: the current exam and every paper, with
// the Review action for papers that wait for a decision.
class DirectorHomeTab extends StatefulWidget {
  const DirectorHomeTab({
    super.key,
    required this.auth,
    required this.onOpenProfile,
    this.acting = false,
    this.onExit,
  });

  final AuthService auth;
  final VoidCallback onOpenProfile;
  // True for a teacher using the Director's authority by handover.
  final bool acting;
  // Leaves the Acting Director pages.
  final VoidCallback? onExit;

  @override
  State<DirectorHomeTab> createState() {
    return _DirectorHomeTabState();
  }
}

class _DirectorHomeTabState extends State<DirectorHomeTab> {
  static const int _all = 0;
  static const int _submitted = 1;
  static const int _notSubmitted = 2;
  static const int _approved = 3;

  late final DashboardService _dashboard;
  late final ProfileService _profiles;
  late final PlanningService _planning;
  late final ReviewService _reviews;

  bool _loading = true;
  ApiException? _error;
  UserProfile? _profile;
  Uint8List? _photoBytes;
  CurrentExam? _exam;
  List<_PaperRow> _rows = [];
  int _unread = 0;

  String _search = '';
  int _filter = _all;
  String? _expandedCode;

  @override
  void initState() {
    super.initState();
    _dashboard = DashboardService(client: widget.auth.client);
    // The bell turns red at once when a notification arrives.
    widget.auth.live.addReceivedListener(_onLive);
    widget.auth.live.addReconnectedListener(_refreshUnread);
    _profiles = ProfileService(client: widget.auth.client);
    _planning = PlanningService(client: widget.auth.client);
    _reviews = ReviewService(client: widget.auth.client);
    _load();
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
      final List<ReviewQueueItem> queue = await _reviews.queue();
      final int unread = await _dashboard.unreadNotifications();
      final List<_PaperRow> rows = [];
      if (widget.acting) {
        // The planning list of a teacher shows only their own courses, so an
        // Acting Director works from the review queue.
        for (final ReviewQueueItem item in queue) {
          rows.add(
            _PaperRow(
              code: item.courseCode,
              title: item.courseTitle,
              status: item.paperStatus,
              setterName: item.setterName,
              queueItem: item,
            ),
          );
        }
      } else {
        for (final CourseExam course in await _planning.listExams()) {
          if (!course.isCurrentExam) {
            continue;
          }
          ReviewQueueItem? waiting;
          for (final ReviewQueueItem item in queue) {
            if (item.paperId == course.paperId) {
              waiting = item;
            }
          }
          rows.add(
            _PaperRow(
              code: course.courseCode,
              title: course.courseTitle,
              status: course.paperStatus,
              setterName: course.setterName,
              exam: course,
              queueItem: waiting,
            ),
          );
        }
      }
      if (!mounted) {
        return;
      }
      setState(() {
        _profile = profile;
        _photoBytes = photo;
        _exam = exam;
        _rows = rows;
        _unread = unread;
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

  Future<void> _openMenu() async {
    await openHomeMenu(
      context,
      widget.auth,
      onProfile: widget.onOpenProfile,
      onRefresh: _load,
    );
  }

  Future<void> _openReview(ReviewQueueItem item) async {
    final bool? decided = await showAppSheet<bool>(
      context,
      ReviewPanel(auth: widget.auth, item: item),
    );
    if (decided == true && mounted) {
      showAppSnackBar(context, 'Your decision was saved.');
    }
    if (mounted) {
      await _load();
    }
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

  Future<void> _remind(CourseExam exam) async {
    final int? paperId = exam.paperId;
    if (paperId == null) {
      return;
    }
    try {
      await _reviews.remind(paperId);
      if (mounted) {
        showAppSnackBar(
          context,
          'A reminder was sent to ${exam.setterName ?? 'the setter'}.',
        );
      }
    } on ApiException catch (error) {
      if (mounted) {
        showAppSnackBar(context, error.message, isError: true);
      }
    }
  }

  void _openDetails(CourseExam exam, String label, StatusTone tone) {
    showAppSheet<void>(
      context,
      TeacherDetailsPanel(
        auth: widget.auth,
        exam: exam,
        statusLabel: label,
        statusTone: tone,
      ),
    );
  }

  // Which chip a paper belongs to.
  int _groupOf(_PaperRow row) {
    final String? status = row.status;
    if (status == 'SUBMITTED' || status == 'HOD_REVIEWED') {
      return _submitted;
    }
    if (status == 'APPROVED' || status == 'RECEIVED' || status == 'ARCHIVED') {
      return _approved;
    }
    return _notSubmitted;
  }

  int _count(int group) {
    int count = 0;
    for (final _PaperRow row in _rows) {
      if (_groupOf(row) == group) {
        count++;
      }
    }
    return count;
  }

  List<_PaperRow> _visible() {
    final String text = _search.trim().toLowerCase();
    final List<_PaperRow> visible = [];
    for (final _PaperRow row in _rows) {
      if (_filter != _all && _groupOf(row) != _filter) {
        continue;
      }
      final String words = '${row.code} ${row.title} ${row.setterName ?? ''}';
      if (text.isNotEmpty && !words.toLowerCase().contains(text)) {
        continue;
      }
      visible.add(row);
    }
    return visible;
  }

  Widget _card(_PaperRow row) {
    final int group = _groupOf(row);
    String badge = 'Not Submitted';
    StatusTone tone = StatusTone.warning;
    String detailLabel = 'Setter';
    if (group == _submitted) {
      badge = 'Waiting for review';
      tone = StatusTone.info;
      detailLabel = 'Submitted by';
    } else if (group == _approved) {
      badge = 'Approved';
      tone = StatusTone.success;
      detailLabel = 'Submitted by';
    } else if (row.status == 'CHANGES_REQUESTED') {
      badge = 'Changes Requested';
    }

    final List<CardAction> actions = [];
    final ReviewQueueItem? waiting = row.queueItem;
    if (waiting != null) {
      actions.add(
        CardAction('Review', () {
          _openReview(waiting);
        }),
      );
    }
    final CourseExam? exam = row.exam;
    if (exam != null &&
        group == _notSubmitted &&
        exam.paperId != null &&
        exam.setterUserId != null) {
      actions.add(
        CardAction('Send Reminder', () {
          _remind(exam);
        }),
      );
    }
    final int? approvedPaperId = exam?.paperId;
    if (group == _approved && approvedPaperId != null) {
      actions.add(
        CardAction('View PDF', () {
          _openPdf(approvedPaperId, row.code);
        }),
      );
    }
    VoidCallback? info;
    if (exam != null) {
      info = () {
        _openDetails(exam, badge, tone);
      };
    }
    Widget? actionRow;
    if (actions.isNotEmpty || info != null) {
      actionRow = CardActionRow(onInfo: info, actions: actions);
    }
    final bool expanded = _expandedCode == row.code;
    return CourseCard(
      code: row.code,
      title: row.title,
      badgeLabel: badge,
      badgeTone: tone,
      detailLabel: detailLabel,
      detail: row.setterName ?? 'Not assigned',
      expanded: expanded,
      actions: actionRow,
      onTap: () {
        setState(() {
          if (expanded) {
            _expandedCode = null;
          } else {
            _expandedCode = row.code;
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

    final int received = _count(_submitted) + _count(_approved);
    final List<Widget> list = [
      SessionHeroCard(
        sessionLabel: _exam?.label,
        receivedCount: received,
        totalCount: _rows.length,
      ),
      const SizedBox(height: AppSpacing.screen),
      AppSearchField(
        hint: 'Search topics...',
        onChanged: (String value) {
          setState(() {
            _search = value;
          });
        },
      ),
      const SizedBox(height: AppSpacing.lg),
      FilterChipBar(
        options: [
          FilterOption('All', count: _rows.length),
          FilterOption('Submitted', count: _count(_submitted)),
          FilterOption('Not Submitted', count: _count(_notSubmitted)),
          FilterOption('Approved', count: _count(_approved)),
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

    final List<_PaperRow> visible = _visible();
    if (_rows.isEmpty) {
      String message = 'Papers appear here for the current session.';
      if (widget.acting) {
        message = 'No paper is waiting for your review.';
      }
      list.add(EmptyState(title: 'No papers yet', message: message));
    } else if (visible.isEmpty) {
      list.add(
        const EmptyState(
          icon: Icons.search_off,
          title: 'No matching papers',
          message: 'Change the search or choose another filter.',
        ),
      );
    }
    for (final _PaperRow row in visible) {
      list.add(_card(row));
    }

    String role = 'Director';
    if (widget.acting) {
      role = 'Acting Director';
    }
    return Column(
      children: [
        UserHeader(
          name: profile.fullName,
          role: role,
          photo: photo,
          hasUnread: _unread > 0,
          onNotifications: _openNotifications,
          onMore: _openMenu,
          onExit: widget.onExit,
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
