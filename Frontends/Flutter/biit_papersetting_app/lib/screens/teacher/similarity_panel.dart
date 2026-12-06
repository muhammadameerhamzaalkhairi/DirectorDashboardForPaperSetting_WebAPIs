import 'package:material_ui/material_ui.dart';

import '../../models/course_exam.dart';
import '../../models/coverage.dart';
import '../../models/similarity.dart';
import '../../services/api_exception.dart';
import '../../services/archive_service.dart';
import '../../services/similarity_service.dart';
import '../../services/teacher_service.dart';
import '../../widgets/shared/bottom_sheet_frame.dart';
import '../../widgets/teacher/similarity_sheet.dart';
import 'archive_panels.dart';

// Runs the similarity check of a draft and shows the score of each past paper.
class SimilarityPanel extends StatefulWidget {
  const SimilarityPanel({
    super.key,
    required this.similarity,
    required this.archive,
    required this.teacher,
    required this.exam,
    required this.versionId,
    required this.numbers,
    this.pollEvery = const Duration(seconds: 2),
  });

  final SimilarityService similarity;
  final ArchiveService archive;
  final TeacherService teacher;
  final CourseExam exam;
  final int versionId;
  // The position each question has in the Full Paper, by paper item.
  final Map<int, int> numbers;
  // How often a "similar wording" check is read until it is finished.
  final Duration pollEvery;

  @override
  State<SimilarityPanel> createState() {
    return _SimilarityPanelState();
  }
}

class _SimilarityPanelState extends State<SimilarityPanel> {
  static const List<String> _modes = ['EXACT', 'SEMANTIC'];
  static const int _attempts = 60;

  int _mode = 0;
  // Counts runs, so a late answer of the other mode is ignored.
  int _run = 0;
  SimilarityReport? _report;
  String? _error;
  List<String> _teachers = [];

  @override
  void initState() {
    super.initState();
    _loadTeachers();
    _check();
  }

  Future<void> _loadTeachers() async {
    try {
      final CoverageMatrix matrix = await widget.teacher.loadMatrix(
        widget.exam.courseExamId,
      );
      final Map<String, List<String>> sections = {};
      for (final MatrixSection section in matrix.sections) {
        final List<String> list = sections[section.teacherName] ?? [];
        list.add(section.sectionName);
        sections[section.teacherName] = list;
      }
      final List<String> lines = [];
      for (final String name in sections.keys) {
        final String names = (sections[name] ?? []).join(', ');
        lines.add('$name: $names');
      }
      if (mounted) {
        setState(() {
          _teachers = lines;
        });
      }
    } on ApiException {
      // The report is still useful without the teacher list.
    }
  }

  Future<void> _check() async {
    _run = _run + 1;
    final int run = _run;
    setState(() {
      _report = null;
      _error = null;
    });
    try {
      SimilarityReport report = await widget.similarity.start(
        widget.versionId,
        _modes[_mode],
      );
      int tries = 0;
      while (report.status == 'PENDING' && tries < _attempts) {
        await Future<void>.delayed(widget.pollEvery);
        if (!mounted || run != _run) {
          return;
        }
        report = await widget.similarity.report(report.runId);
        tries = tries + 1;
      }
      if (!mounted || run != _run) {
        return;
      }
      setState(() {
        if (report.status == 'COMPLETED') {
          _report = report;
        } else if (report.status == 'PENDING') {
          _error = 'The check is still running. Open the report again later.';
        } else {
          _error = 'The check failed. Try again.';
        }
      });
    } on ApiException catch (error) {
      if (mounted && run == _run) {
        setState(() {
          _error = error.message;
        });
      }
    }
  }

  // The past papers that share at least one question, highest score first.
  List<SimilaritySource> _sources(SimilarityReport report) {
    final List<SimilaritySource> sources = [];
    for (final SimilaritySource source in report.sources) {
      if (source.percent > 0) {
        sources.add(source);
      }
    }
    sources.sort((SimilaritySource first, SimilaritySource second) {
      return second.percent.compareTo(first.percent);
    });
    return sources;
  }

  SimilarityMatch _match(SimilarityReport report, SimilaritySource source) {
    final List<String> numbers = [];
    final List<String> details = [];
    for (final QuestionMatch match in report.matches) {
      if (match.sourceVersionId != source.sourceVersionId) {
        continue;
      }
      final int position =
          widget.numbers[match.currentItemId] ?? match.currentNumber;
      final String number = 'Q$position';
      if (!numbers.contains(number)) {
        numbers.add(number);
      }
      final String sentence = match.sentence(position, report.mode == 'EXACT');
      details.add('$sentence\nPast question: ${match.sourceQuestion}');
    }
    return SimilarityMatch(
      courseCode: widget.exam.courseCode,
      paperLabel: '${source.sessionName} · ${source.examType}',
      percent: source.percent.round(),
      questions: 'Current questions: ${numbers.join(', ')}',
      details: details,
    );
  }

  void _open(SimilaritySource source) {
    showAppSheet<CopiedQuestions>(
      context,
      ArchivePaperPanel(
        service: widget.archive,
        versionId: widget.versionId,
        sourceVersionId: source.sourceVersionId,
        courseTitle: widget.exam.courseTitle,
        canCopy: false,
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    final SimilarityReport? report = _report;
    final List<SimilarityMatch> matches = [];
    List<SimilaritySource> sources = [];
    if (report != null) {
      sources = _sources(report);
      for (final SimilaritySource source in sources) {
        matches.add(_match(report, source));
      }
    }
    String teachers = '${_teachers.length} teachers';
    if (_teachers.length == 1) {
      teachers = '1 teacher';
    }
    return SimilaritySheet(
      teachersLine: teachers,
      teacherDetails: _teachers,
      matches: matches,
      calculating: report == null && _error == null,
      errorMessage: _error,
      modeIndex: _mode,
      onMode: (int mode) {
        if (mode != _mode) {
          _mode = mode;
          _check();
        }
      },
      onOpenMatch: (int index) {
        _open(sources[index]);
      },
    );
  }
}
