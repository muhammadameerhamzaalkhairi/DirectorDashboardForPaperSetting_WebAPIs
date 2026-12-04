import 'package:material_ui/material_ui.dart';

import '../../models/archive.dart';
import '../../models/workspace.dart';
import '../../services/api_exception.dart';
import '../../services/archive_service.dart';
import '../../widgets/shared/app_button.dart';
import '../../widgets/shared/archived_question_card.dart';
import '../../widgets/shared/bottom_sheet_frame.dart';
import '../../widgets/shared/state_views.dart';
import '../../widgets/shared/status_badge.dart';
import '../../widgets/teacher/archive_widgets.dart';

// Browsing approved past papers of the course and copying questions from them.
// "Copy" keeps the questions in memory; Paste in the workspace reviews them.

class CopiedQuestions {
  const CopiedQuestions(this.paper, this.questions);

  final ArchivePaper paper;
  final List<ArchiveQuestion> questions;
}

// The text of a past question with its parts, one per line.
String archiveText(ArchiveQuestion question) {
  final WorkspaceItem item = question.item;
  final List<String> lines = [item.fullText];
  if (!item.isSimple) {
    for (final QuestionPart part in item.parts) {
      lines.add('${part.label} ${part.text}');
    }
  }
  return lines.join('\n');
}

// "Past Papers": every approved paper this draft may reuse.
class ArchiveSourcesPanel extends StatefulWidget {
  const ArchiveSourcesPanel({
    super.key,
    required this.service,
    required this.versionId,
    required this.courseTitle,
    required this.canCopy,
  });

  final ArchiveService service;
  final int versionId;
  final String courseTitle;
  // Only the setter of an editable draft copies.
  final bool canCopy;

  @override
  State<ArchiveSourcesPanel> createState() {
    return _ArchiveSourcesPanelState();
  }
}

class _ArchiveSourcesPanelState extends State<ArchiveSourcesPanel> {
  List<ArchiveSource>? _sources;
  String? _error;

  @override
  void initState() {
    super.initState();
    _load();
  }

  Future<void> _load() async {
    setState(() {
      _error = null;
    });
    try {
      final List<ArchiveSource> sources = await widget.service.sources(
        widget.versionId,
      );
      if (mounted) {
        setState(() {
          _sources = sources;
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

  Future<void> _view(ArchiveSource source) async {
    final CopiedQuestions? copied = await showAppSheet<CopiedQuestions>(
      context,
      ArchivePaperPanel(
        service: widget.service,
        versionId: widget.versionId,
        sourceVersionId: source.sourceVersionId,
        courseTitle: widget.courseTitle,
        canCopy: widget.canCopy,
      ),
    );
    if (copied != null && mounted) {
      Navigator.pop(context, copied);
    }
  }

  @override
  Widget build(BuildContext context) {
    final List<Widget> children = [];
    final List<ArchiveSource>? sources = _sources;
    final String? failure = _error;
    if (failure != null) {
      children.add(ErrorState(message: failure, onRetry: _load));
    } else if (sources == null) {
      children.add(const LoadingView());
    } else if (sources.isEmpty) {
      children.add(
        const EmptyState(
          title: 'No past papers',
          message: 'This course has no approved paper from an earlier exam.',
        ),
      );
    } else {
      for (final ArchiveSource source in sources) {
        children.add(
          ArchiveSourceCard(
            courseCode: source.courseCode,
            title: source.label,
            line:
                '${source.questionCount} questions • '
                '${marksText(source.marks)} marks',
            onView: () {
              _view(source);
            },
          ),
        );
      }
    }
    return BottomSheetFrame(
      title: 'Past Papers',
      subtitle: widget.courseTitle,
      children: children,
    );
  }
}

// "Archived Paper": the questions of one past paper.
class ArchivePaperPanel extends StatefulWidget {
  const ArchivePaperPanel({
    super.key,
    required this.service,
    required this.versionId,
    required this.sourceVersionId,
    required this.courseTitle,
    required this.canCopy,
  });

  final ArchiveService service;
  final int versionId;
  final int sourceVersionId;
  final String courseTitle;
  final bool canCopy;

  @override
  State<ArchivePaperPanel> createState() {
    return _ArchivePaperPanelState();
  }
}

class _ArchivePaperPanelState extends State<ArchivePaperPanel> {
  ArchivePaper? _paper;
  String? _error;

  @override
  void initState() {
    super.initState();
    _load();
  }

  Future<void> _load() async {
    setState(() {
      _error = null;
    });
    try {
      final ArchivePaper paper = await widget.service.paper(
        widget.versionId,
        widget.sourceVersionId,
      );
      if (mounted) {
        setState(() {
          _paper = paper;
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

  void _copy(ArchivePaper paper, List<ArchiveQuestion> questions) {
    Navigator.pop(context, CopiedQuestions(paper, questions));
  }

  @override
  Widget build(BuildContext context) {
    final ArchivePaper? paper = _paper;
    if (paper == null) {
      Widget content = const LoadingView();
      final String? failure = _error;
      if (failure != null) {
        content = ErrorState(message: failure, onRetry: _load);
      }
      return BottomSheetFrame(title: 'Archived Paper', children: [content]);
    }
    final List<Widget> children = [];
    for (final ArchiveQuestion question in paper.questions) {
      VoidCallback? copy;
      if (widget.canCopy) {
        copy = () {
          _copy(paper, [question]);
        };
      }
      children.add(
        ArchivedQuestionCard(
          numberLabel: 'Question ${question.number}',
          marksLabel: '${marksText(question.item.marks)} marks',
          text: archiveText(question),
          onCopy: copy,
        ),
      );
    }
    Widget? footer;
    if (widget.canCopy && paper.questions.isNotEmpty) {
      footer = AppButton(
        label: 'Copy whole paper',
        icon: Icons.copy,
        expand: true,
        onPressed: () {
          _copy(paper, paper.questions);
        },
      );
    }
    return BottomSheetFrame(
      title: 'Archived Paper',
      titleBadge: const StatusBadge(
        label: 'Approved',
        tone: StatusTone.success,
      ),
      subtitle:
          '${widget.courseTitle} • ${paper.source.label} • '
          '${paper.questions.length} Questions • '
          '${marksText(paper.source.marks)} Marks',
      footer: footer,
      children: children,
    );
  }
}
