import 'dart:typed_data';

import 'package:material_ui/material_ui.dart';

import '../../models/current_exam.dart';
import '../../models/handover_paper.dart';
import '../../models/user_profile.dart';
import '../../services/api_exception.dart';
import '../../services/auth_service.dart';
import '../../services/dashboard_service.dart';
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
import '../shared/account_actions.dart';

// Data Cell home: current session, receipt progress and the approved papers.
// "Submitted" means Data Cell has received the sealed printed packet.
class DataCellHomeTab extends StatefulWidget {
  const DataCellHomeTab({
    super.key,
    required this.auth,
    required this.onOpenProfile,
  });

  final AuthService auth;
  final VoidCallback onOpenProfile;

  @override
  State<DataCellHomeTab> createState() {
    return _DataCellHomeTabState();
  }
}

class _DataCellHomeTabState extends State<DataCellHomeTab> {
  // Positions of the filter chips.
  static const int _all = 0;
  static const int _submitted = 1;
  static const int _notSubmitted = 2;

  late final DashboardService _dashboard;
  late final ProfileService _profiles;

  bool _loading = true;
  ApiException? _error;

  UserProfile? _profile;
  Uint8List? _photoBytes;
  CurrentExam? _exam;
  List<HandoverPaper> _papers = [];
  int _unread = 0;

  String _search = '';
  int _filter = _all;
  int? _expandedPaperId;

  @override
  void initState() {
    super.initState();
    _dashboard = DashboardService(client: widget.auth.client);
    _profiles = ProfileService(client: widget.auth.client);
    _load();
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
      final List<HandoverPaper> papers = await _dashboard.handoverPapers();
      final int unread = await _dashboard.unreadNotifications();
      if (!mounted) {
        return;
      }
      setState(() {
        _profile = profile;
        _photoBytes = photo;
        _exam = exam;
        _papers = papers;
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

  void _openNotifications() {
    showAppSnackBar(context, 'The notification list is not connected yet.');
  }

  void _recordReceipt() {
    showAppSnackBar(
      context,
      'Recording the sealed packet is not connected yet.',
    );
  }

  // The papers that match the search text and the selected chip.
  List<HandoverPaper> _visiblePapers() {
    final String text = _search.trim().toLowerCase();
    final List<HandoverPaper> visible = [];
    for (final HandoverPaper paper in _papers) {
      if (_filter == _submitted && !paper.received) {
        continue;
      }
      if (_filter == _notSubmitted && paper.received) {
        continue;
      }
      final String words = '${paper.courseCode} ${paper.courseTitle ?? ''}';
      if (text.isNotEmpty && !words.toLowerCase().contains(text)) {
        continue;
      }
      visible.add(paper);
    }
    return visible;
  }

  Widget _paperCard(HandoverPaper paper) {
    // Received papers come without a title: the code takes its place.
    String code = paper.courseCode;
    String title = paper.courseTitle ?? '';
    if (paper.courseTitle == null) {
      code = '${paper.examType} Term';
      title = paper.courseCode;
    }
    String badge = 'Not Submitted';
    StatusTone tone = StatusTone.warning;
    String detailLabel = 'Setter';
    Widget? actions = CardActionRow(
      actions: [
        CardAction('Submit', _recordReceipt, icon: Icons.check_circle_outline),
      ],
    );
    if (paper.received) {
      badge = 'Submitted';
      tone = StatusTone.success;
      detailLabel = 'Delivered by';
      actions = null;
    }
    final bool expanded = _expandedPaperId == paper.paperId;
    return CourseCard(
      code: code,
      title: title,
      badgeLabel: badge,
      badgeTone: tone,
      detailLabel: detailLabel,
      detail: paper.personName,
      expanded: expanded,
      actions: actions,
      onTap: () {
        setState(() {
          if (expanded) {
            _expandedPaperId = null;
          } else {
            _expandedPaperId = paper.paperId;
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

    int received = 0;
    for (final HandoverPaper paper in _papers) {
      if (paper.received) {
        received++;
      }
    }

    ImageProvider? photo;
    final Uint8List? bytes = _photoBytes;
    if (bytes != null) {
      photo = MemoryImage(bytes);
    }

    final List<Widget> list = [
      SessionHeroCard(
        sessionLabel: _exam?.label,
        receivedCount: received,
        totalCount: _papers.length,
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
          FilterOption('All', count: _papers.length),
          FilterOption('Submitted', count: received),
          FilterOption('Not Submitted', count: _papers.length - received),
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

    final List<HandoverPaper> visible = _visiblePapers();
    if (_papers.isEmpty) {
      list.add(
        const EmptyState(
          title: 'No approved papers yet',
          message: 'Papers appear here after the Director approves them.',
        ),
      );
    } else if (visible.isEmpty) {
      list.add(
        const EmptyState(
          icon: Icons.search_off,
          title: 'No matching papers',
          message: 'Change the search or choose another filter.',
        ),
      );
    }
    for (final HandoverPaper paper in visible) {
      list.add(_paperCard(paper));
      list.add(const SizedBox(height: AppSpacing.md));
    }

    return Column(
      children: [
        UserHeader(
          name: profile.fullName,
          role: profile.designation ?? 'Data Cell',
          photo: photo,
          hasUnread: _unread > 0,
          onNotifications: _openNotifications,
          onMore: _openMenu,
        ),
        // A Column keeps the search field alive while the list changes.
        Expanded(
          child: SingleChildScrollView(
            padding: const EdgeInsets.all(AppSpacing.screen),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.stretch,
              children: list,
            ),
          ),
        ),
      ],
    );
  }
}
