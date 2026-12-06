import 'package:material_ui/material_ui.dart';

import '../../models/archive.dart';
import '../../models/course_exam.dart';
import '../../models/workspace.dart';
import '../../services/api_exception.dart';
import '../../services/archive_service.dart';
import '../../services/auth_service.dart';
import '../../services/planning_service.dart';
import '../../services/workspace_service.dart';
import '../../theme/app_dimensions.dart';
import '../../widgets/shared/app_text_field.dart';
import '../../widgets/shared/bottom_sheet_frame.dart';
import '../../widgets/shared/filter_chips.dart';
import '../../widgets/shared/headers.dart';
import '../../widgets/shared/state_views.dart';
import '../../widgets/teacher/archive_widgets.dart';
import '../teacher/archive_panels.dart';

// A past paper together with the draft that may read it.
class _ArchiveEntry {
  _ArchiveEntry(this.source, this.draftVersionId, this.courseTitle);

  final ArchiveSource source;
  // The archive API answers for the draft of a course, so the draft opens it.
  final int draftVersionId;
  final String courseTitle;
}

// "Archived Papers" of the Teacher, Director and Acting Director: the approved
// past papers of the courses that have a paper draft or submission. The archive API works from a draft, so a course
// without a draft shows nothing yet.
class ArchivedPapersTab extends StatefulWidget {
  const ArchivedPapersTab({super.key, required this.auth});

  final AuthService auth;

  @override
  State<ArchivedPapersTab> createState() {
    return _ArchivedPapersTabState();
  }
}

class _ArchivedPapersTabState extends State<ArchivedPapersTab> {
  late final PlanningService _planning;
  late final WorkspaceService _drafts;
  late final ArchiveService _archive;

  bool _loading = true;
  String? _error;
  // Courses that were skipped because their archive could not be read.
  int _skipped = 0;
  final List<_ArchiveEntry> _entries = [];

  String _search = '';
  String? _session;
  String? _examType;

  @override
  void initState() {
    super.initState();
    _planning = PlanningService(client: widget.auth.client);
    _drafts = WorkspaceService(client: widget.auth.client);
    _archive = ArchiveService(client: widget.auth.client);
    _load();
  }

  Future<void> _load() async {
    setState(() {
      _loading = true;
      _error = null;
      _skipped = 0;
      _entries.clear();
    });
    try {
      final List<CourseExam> exams = await _planning.listExams();
      // One draft per course is enough: its past papers are the same.
      final Set<int> doneOfferings = {};
      final Set<int> seenSources = {};
      int skipped = 0;
      for (final CourseExam exam in exams) {
        final int? paperId = exam.paperId;
        if (paperId == null || doneOfferings.contains(exam.offeringId)) {
          continue;
        }
        try {
          final int? versionId = await _drafts.latestVersionId(paperId);
          if (versionId == null) {
            continue;
          }
          final List<ArchiveSource> sources = await _archive.sources(versionId);
          doneOfferings.add(exam.offeringId);
          for (final ArchiveSource source in sources) {
            if (seenSources.add(source.sourceVersionId)) {
              _entries.add(_ArchiveEntry(source, versionId, exam.courseTitle));
            }
          }
        } on ApiException {
          skipped = skipped + 1;
        }
      }
      if (mounted) {
        setState(() {
          _skipped = skipped;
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

  // The values of one filter, without repeats.
  List<String> _sessions() {
    final List<String> values = [];
    for (final _ArchiveEntry entry in _entries) {
      if (!values.contains(entry.source.sessionName)) {
        values.add(entry.source.sessionName);
      }
    }
    return values;
  }

  List<String> _examTypes() {
    final List<String> values = [];
    for (final _ArchiveEntry entry in _entries) {
      if (!values.contains(entry.source.examType)) {
        values.add(entry.source.examType);
      }
    }
    return values;
  }

  List<_ArchiveEntry> _visible() {
    final String text = _search.trim().toLowerCase();
    final List<_ArchiveEntry> visible = [];
    for (final _ArchiveEntry entry in _entries) {
      final ArchiveSource source = entry.source;
      if (_session != null && source.sessionName != _session) {
        continue;
      }
      if (_examType != null && source.examType != _examType) {
        continue;
      }
      final String searchable =
          '${source.courseCode} ${entry.courseTitle} ${source.label}'
              .toLowerCase();
      if (text.isNotEmpty && !searchable.contains(text)) {
        continue;
      }
      visible.add(entry);
    }
    return visible;
  }

  void _open(_ArchiveEntry entry) {
    showAppSheet<CopiedQuestions>(
      context,
      ArchivePaperPanel(
        service: _archive,
        versionId: entry.draftVersionId,
        sourceVersionId: entry.source.sourceVersionId,
        courseTitle: entry.courseTitle,
        canCopy: false,
      ),
    );
  }

  Widget _body() {
    final String? failure = _error;
    if (failure != null) {
      return ErrorState(message: failure, onRetry: _load);
    }
    if (_loading) {
      return const LoadingView();
    }
    final List<Widget> list = [
      AppSearchField(
        hint: 'Search papers...',
        onChanged: (String value) {
          setState(() {
            _search = value;
          });
        },
      ),
      const SizedBox(height: AppSpacing.lg),
      Row(
        children: [
          FilterDropdownChip(
            label: 'Session',
            values: _sessions(),
            selected: _session,
            onChanged: (String? value) {
              setState(() {
                _session = value;
              });
            },
          ),
          const SizedBox(width: AppSpacing.md),
          FilterDropdownChip(
            label: 'Exam Type',
            values: _examTypes(),
            selected: _examType,
            onChanged: (String? value) {
              setState(() {
                _examType = value;
              });
            },
          ),
        ],
      ),
      const SizedBox(height: AppSpacing.lg),
    ];
    final List<_ArchiveEntry> visible = _visible();
    if (_entries.isEmpty) {
      list.add(
        const EmptyState(
          title: 'No archived papers',
          message:
              'Approved papers of your courses appear here once a course has '
              'a paper draft and an earlier approved paper.',
        ),
      );
    } else if (visible.isEmpty) {
      list.add(
        const EmptyState(
          icon: Icons.search_off,
          title: 'No matching papers',
          message: 'Change the search or the filters.',
        ),
      );
    }
    for (final _ArchiveEntry entry in visible) {
      final ArchiveSource source = entry.source;
      list.add(
        ArchiveSourceCard(
          courseCode: source.courseCode,
          title: '${entry.courseTitle} · ${source.label}',
          line:
              '${source.questionCount} questions • '
              '${marksText(source.marks)} marks',
          onView: () {
            _open(entry);
          },
        ),
      );
    }
    if (_skipped > 0) {
      list.add(
        EmptyState(
          icon: Icons.info_outline,
          title: 'Some courses could not be read',
          message:
              '$_skipped course(s) were skipped. Open this tab again to retry.',
        ),
      );
    }
    return SingleChildScrollView(
      padding: const EdgeInsets.all(AppSpacing.screen),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: list,
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    return Column(
      children: [
        const ScreenHeader(title: 'Archived Papers', showLogo: true),
        Expanded(child: _body()),
      ],
    );
  }
}
