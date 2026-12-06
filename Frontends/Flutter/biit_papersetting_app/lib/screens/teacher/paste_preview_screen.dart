import 'package:flutter/services.dart';
import 'package:material_ui/material_ui.dart';

import '../../models/archive.dart';
import '../../models/workspace.dart';
import '../../services/api_exception.dart';
import '../../services/archive_service.dart';
import '../../services/workspace_service.dart';
import '../../theme/app_dimensions.dart';
import '../../widgets/shared/app_banner.dart';
import '../../widgets/shared/app_button.dart';
import '../../widgets/shared/app_dropdown.dart';
import '../../widgets/shared/clo_multi_select.dart';
import '../../widgets/shared/editor_toolbar.dart';
import '../../widgets/shared/footer_bar.dart';
import '../../widgets/shared/footer_messages.dart';
import '../../widgets/shared/headers.dart';
import '../../widgets/shared/state_views.dart';
import '../../widgets/teacher/archive_widgets.dart';
import '../../widgets/teacher/question_editor_widgets.dart';
import 'archive_panels.dart';
import 'question_form.dart';

// One copied question being reviewed.
class _Entry {
  _Entry(this.source, this.form);

  final ArchiveQuestion source;
  final QuestionForm form;
  bool expanded = false;
}

// "Paste Preview": the copied questions, editable, with their effect on the
// paper. Nothing is saved until "Paste into Paper". Closes with true after
// pasting.
class PastePreviewScreen extends StatefulWidget {
  const PastePreviewScreen({
    super.key,
    required this.archive,
    required this.drafts,
    required this.workspace,
    required this.copied,
  });

  final ArchiveService archive;
  final WorkspaceService drafts;
  final Workspace workspace;
  final CopiedQuestions copied;

  @override
  State<PastePreviewScreen> createState() {
    return _PastePreviewScreenState();
  }
}

class _PastePreviewScreenState extends State<PastePreviewScreen> {
  late Workspace _workspace;
  final List<_Entry> _entries = [];
  // Entries taken out; their text boxes are released with the screen.
  final List<_Entry> _removed = [];
  bool _instructions = false;
  bool _pasting = false;
  bool _conflict = false;
  List<String> _problems = [];

  @override
  void initState() {
    super.initState();
    _workspace = widget.workspace;
    for (final ArchiveQuestion question in widget.copied.questions) {
      final QuestionForm form = QuestionForm.from(question.item);
      // Images are copied with their parts, so those parts keep their keys.
      if (question.imageCount > 0 && !question.item.isSimple) {
        form.structureLocked = true;
      }
      _entries.add(_Entry(question, form));
    }
  }

  @override
  void dispose() {
    for (final _Entry entry in [..._entries, ..._removed]) {
      entry.form.dispose();
    }
    super.dispose();
  }

  double get _selected {
    double total = 0;
    for (final _Entry entry in _entries) {
      total = total + entry.form.total;
    }
    return total;
  }

  // The edited questions as the API expects them. Null after showing the first
  // thing still missing.
  List<Map<String, dynamic>>? _request() {
    for (final _Entry entry in _entries) {
      final String? problem = entry.form.problem();
      if (problem != null) {
        setState(() {
          entry.expanded = true;
          _problems = ['Past Q${entry.source.number}: $problem'];
        });
        return null;
      }
    }
    final List<Map<String, dynamic>> questions = [];
    for (final _Entry entry in _entries) {
      final Map<String, dynamic> body = entry.form.request('', 'MAIN');
      final WorkspaceItem original = entry.source.item;
      // An older question keeps its stem and part text apart. The editor shows
      // them as one text, so an unedited text is sent back as it was saved.
      final bool unedited =
          original.isSimple &&
          entry.form.text.text.trim() == original.fullText.trim();
      if (unedited) {
        body['prompt'] = original.prompt;
        final List<dynamic> savedParts = body['parts'] as List<dynamic>;
        final Map<String, dynamic> firstPart =
            savedParts.first as Map<String, dynamic>;
        firstPart['text'] = original.parts.first.text;
      }
      questions.add({
        'sourceItemId': entry.source.sourceItemId,
        'prompt': body['prompt'],
        'difficulty': body['difficulty'],
        'parts': body['parts'],
        'cloMappings': body['cloMappings'],
      });
    }
    return questions;
  }

  Future<void> _paste() async {
    final List<Map<String, dynamic>>? questions = _request();
    if (questions == null || _pasting) {
      return;
    }
    setState(() {
      _pasting = true;
      _conflict = false;
      _problems = [];
    });
    try {
      final int source = widget.copied.paper.source.sourceVersionId;
      // The server checks topics, CLOs and marks before anything is saved.
      final List<String> problems = await widget.archive.check(
        _workspace.paperVersionId,
        source,
        questions,
      );
      if (problems.isEmpty) {
        await widget.archive.paste(
          _workspace.paperVersionId,
          source,
          questions,
          _workspace.rowVersion,
          includeInstructions: _instructions,
        );
        if (mounted) {
          Navigator.pop(context, true);
        }
        return;
      }
      if (mounted) {
        setState(() {
          _pasting = false;
          _problems = problems;
        });
      }
    } on ApiException catch (error) {
      if (mounted) {
        setState(() {
          _pasting = false;
          _problems = [error.message];
          _conflict = error.code == 'VERSION_CONFLICT';
        });
      }
    }
  }

  // Takes the new row version and keeps the edits.
  Future<void> _getLatest() async {
    try {
      final Workspace latest = await widget.drafts.load(
        _workspace.paperVersionId,
      );
      if (mounted) {
        setState(() {
          _workspace = latest;
          _conflict = false;
          _problems = [];
          if (!latest.isEditable) {
            _problems = ['This draft can no longer be changed.'];
          }
        });
      }
    } on ApiException catch (error) {
      if (mounted) {
        setState(() {
          _problems = [error.message];
        });
      }
    }
  }

  Future<void> _pasteText(TextEditingController target) async {
    final ClipboardData? data = await Clipboard.getData(Clipboard.kTextPlain);
    final String? copied = data?.text;
    if (copied != null && mounted) {
      setState(() {
        target.text = '${target.text}$copied';
      });
    }
  }

  List<DropdownOption<int>> _topics() {
    final List<DropdownOption<int>> options = [];
    for (final topic in _workspace.topics) {
      options.add(DropdownOption<int>(topic.topicId, topic.title));
    }
    return options;
  }

  List<CloOption> _clos() {
    final List<CloOption> options = [];
    for (final WorkspaceClo clo in _workspace.clos) {
      options.add(CloOption(clo.examCloId, clo.code, clo.statement));
    }
    return options;
  }

  // The fields of one part.
  QuestionFields _partFields(PartForm part) {
    return QuestionFields(
      showScoring: part.subParts.isEmpty,
      topics: _topics(),
      topicId: part.topicId,
      onTopicChanged: (int? value) {
        setState(() {
          part.topicId = value;
        });
      },
      clos: _clos(),
      selectedCloIds: part.cloIds,
      onClosChanged: (Set<int> value) {
        setState(() {
          part.cloIds = value;
        });
      },
      difficulty: part.difficulty,
      onDifficultyChanged: (String value) {
        setState(() {
          part.difficulty = value;
        });
      },
      marksController: part.marks,
      onMarksChanged: (String value) {
        setState(() {});
      },
      textController: part.text,
      onTool: (EditorTool tool) {
        _pasteText(part.text);
      },
    );
  }

  void _addPartEditors(List<PartForm> parts, int level, List<Widget> editors) {
    for (int index = 0; index < parts.length; index++) {
      final PartForm part = parts[index];
      // Parts keep their structure when pasted, so the bin stays disabled.
      editors.add(
        QuestionPartEditor(
          key: ObjectKey(part),
          label: 'Part ${QuestionForm.partLabel(level, index)}',
          fields: _partFields(part),
          onDelete: null,
        ),
      );
      _addPartEditors(part.subParts, level + 1, editors);
    }
  }

  List<Widget> _editor(QuestionForm form) {
    final List<Widget> editors = [
      QuestionFields(
        topics: _topics(),
        topicId: form.topicId,
        onTopicChanged: (int? value) {
          setState(() {
            form.topicId = value;
          });
        },
        clos: _clos(),
        selectedCloIds: form.cloIds,
        onClosChanged: (Set<int> value) {
          setState(() {
            form.cloIds = value;
          });
        },
        difficulty: form.difficulty,
        onDifficultyChanged: (String value) {
          setState(() {
            form.difficulty = value;
          });
        },
        marksController: form.marks,
        totalLabel: marksText(form.total),
        marksFromParts: form.parts.isNotEmpty,
        onMarksChanged: (String value) {
          setState(() {});
        },
        textController: form.text,
        onTool: (EditorTool tool) {
          _pasteText(form.text);
        },
      ),
    ];
    _addPartEditors(form.parts, 0, editors);
    return editors;
  }

  Widget _card(_Entry entry) {
    String? note;
    if (entry.source.imageCount > 0) {
      note = '${entry.source.imageCount} image(s) will be copied.';
    }
    return PasteQuestionCard(
      key: ObjectKey(entry),
      title:
          'Past Q${entry.source.number} · '
          '${marksText(entry.form.total)} marks',
      text: entry.form.text.text,
      expanded: entry.expanded,
      note: note,
      // What the server found outside this exam's topics and CLOs.
      problems: entry.source.issues,
      editor: _editor(entry.form),
      onToggle: () {
        setState(() {
          entry.expanded = !entry.expanded;
        });
      },
      onRemove: () {
        setState(() {
          _entries.remove(entry);
          _removed.add(entry);
          _problems = [];
        });
      },
    );
  }

  @override
  Widget build(BuildContext context) {
    final double after = _workspace.mainMarks + _selected;
    String? warning;
    if (after > _workspace.requiredMarks) {
      warning =
          'This goes over the required marks. You can paste and adjust later, '
          'but the paper cannot be submitted like this.';
    }
    ValueChanged<bool>? instructions;
    final String text = widget.copied.paper.instructions?.trim() ?? '';
    if (text.isNotEmpty) {
      instructions = (bool value) {
        setState(() {
          _instructions = value;
        });
      };
    }
    String count = '${_entries.length} questions';
    if (_entries.length == 1) {
      count = '1 question';
    }
    final List<Widget> content = [
      PasteImpactCard(
        source: 'From ${widget.copied.paper.source.label}',
        summary:
            '${_entries.length} $count · ${marksText(_selected)} marks '
            'selected',
        marksLine:
            'Full Paper: ${marksText(_workspace.mainMarks)} → '
            '${marksText(after)} of '
            '${marksText(_workspace.requiredMarks)} marks',
        warning: warning,
        copyInstructions: _instructions,
        onCopyInstructions: instructions,
      ),
    ];
    if (_entries.isEmpty) {
      content.add(
        const EmptyState(
          title: 'Nothing selected',
          message: 'Go back and copy questions again.',
        ),
      );
    }
    for (final _Entry entry in _entries) {
      content.add(const SizedBox(height: AppSpacing.md));
      content.add(_card(entry));
    }

    final List<Widget> messages = [];
    for (int index = 0; index < _problems.length && index < 3; index++) {
      messages.add(
        AppBanner(message: _problems[index], tone: BannerTone.error),
      );
    }
    if (_conflict) {
      messages.add(
        AppButton(
          label: 'Get latest version',
          variant: AppButtonVariant.outline,
          size: AppButtonSize.medium,
          expand: true,
          onPressed: _getLatest,
        ),
      );
    }
    VoidCallback? paste;
    if (_entries.isNotEmpty) {
      paste = _paste;
    }
    return Scaffold(
      body: SafeArea(
        child: Column(
          children: [
            ScreenHeader(
              title: 'Paste Preview',
              subtitle: _workspace.courseTitle,
              onBack: () {
                Navigator.pop(context);
              },
            ),
            Expanded(
              child: SingleChildScrollView(
                padding: const EdgeInsets.all(AppSpacing.screen),
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.stretch,
                  children: content,
                ),
              ),
            ),
            FooterMessages(children: messages),
            FooterBar(
              label: 'Paste into Paper',
              busy: _pasting,
              onPressed: paste,
              secondaryLabel: 'Cancel',
              onSecondary: () {
                Navigator.pop(context);
              },
            ),
          ],
        ),
      ),
    );
  }
}
