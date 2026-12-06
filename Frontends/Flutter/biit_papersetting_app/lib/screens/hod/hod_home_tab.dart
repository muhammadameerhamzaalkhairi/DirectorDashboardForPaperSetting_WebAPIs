import 'dart:typed_data';

import 'package:material_ui/material_ui.dart';

import '../../models/course_exam.dart';
import '../../models/current_exam.dart';
import '../../models/user_profile.dart';
import '../../services/api_exception.dart';
import '../../services/auth_service.dart';
import '../../services/dashboard_service.dart';
import '../../services/planning_service.dart';
import '../../services/profile_service.dart';
import '../../theme/app_dimensions.dart';
import '../../widgets/shared/app_snack_bar.dart';
import '../../widgets/shared/app_text_field.dart';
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

// HOD home: the current exam and the paper status of the department's courses.
class HodHomeTab extends StatefulWidget {
  const HodHomeTab({
    super.key,
    required this.auth,
    required this.onOpenProfile,
  });

  final AuthService auth;
  final VoidCallback onOpenProfile;

  @override
  State<HodHomeTab> createState() {
    return _HodHomeTabState();
  }
}

class _HodHomeTabState extends State<HodHomeTab> {
  // Positions of the filter chips; they are also the paper groups.
  static const int _all = 0;
  static const int _submitted = 1;
  static const int _notSubmitted = 2;
  static const int _approved = 3;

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

  String _search = '';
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
      final List<CourseExam> all = await _planning.listExams();
      final int unread = await _dashboard.unreadNotifications();
      if (!mounted) {
        return;
      }
      final List<CourseExam> current = [];
      for (final CourseExam item in all) {
        if (item.isCurrentExam) {
          current.add(item);
        }
      }
      setState(() {
        _profile = profile;
        _photoBytes = photo;
        _exam = exam;
        _exams = current;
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

  void _openReview() {
    showAppSnackBar(context, 'Reviewing a paper is not connected yet.');
  }

  void _openDetails() {
    showAppSnackBar(context, 'Course details are not connected yet.');
  }

  // Which chip a paper belongs to.
  int _groupOf(CourseExam exam) {
    final String? status = exam.paperStatus;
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
    for (final CourseExam exam in _exams) {
      if (_groupOf(exam) == group) {
        count++;
      }
    }
    return count;
  }

  List<CourseExam> _visibleExams() {
    final String text = _search.trim().toLowerCase();
    final List<CourseExam> visible = [];
    for (final CourseExam exam in _exams) {
      if (_filter != _all && _groupOf(exam) != _filter) {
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

  Widget _examCard(CourseExam exam) {
    final int group = _groupOf(exam);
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
    } else if (exam.paperStatus == 'CHANGES_REQUESTED') {
      badge = 'Changes Requested';
    }

    Widget? actions;
    if (group != _notSubmitted) {
      actions = CardActionRow(
        onInfo: _openDetails,
        actions: [CardAction('Review', _openReview)],
      );
    }
    final bool expanded = _expandedExamId == exam.courseExamId;
    return CourseCard(
      code: exam.courseCode,
      title: exam.courseTitle,
      badgeLabel: badge,
      badgeTone: tone,
      detailLabel: detailLabel,
      detail: exam.setterName ?? 'Not assigned',
      expanded: expanded,
      actions: actions,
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

  // "HOD • CS"
  String _roleLine() {
    if (_exams.isEmpty) {
      return 'HOD';
    }
    return 'HOD • ${_exams.first.departmentCode}';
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

    final List<Widget> list = [
      SessionHeroCard(sessionLabel: _exam?.label),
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
          FilterOption('All', count: _exams.length),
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

    final List<CourseExam> visible = _visibleExams();
    if (_exams.isEmpty) {
      list.add(
        const EmptyState(
          title: 'No courses yet',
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
    for (final CourseExam exam in visible) {
      list.add(_examCard(exam));
    }

    return Column(
      children: [
        UserHeader(
          name: profile.fullName,
          role: _roleLine(),
          photo: photo,
          hasUnread: _unread > 0,
          onNotifications: _openNotifications,
          onMore: _openMenu,
        ),
        // Built lazily: a department can have many courses.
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
