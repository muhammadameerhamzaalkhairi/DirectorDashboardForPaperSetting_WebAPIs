import 'package:file_picker/file_picker.dart';
import 'package:flutter/services.dart';
import 'package:material_ui/material_ui.dart';

import '../../models/app_notification.dart';
import '../../models/review.dart';
import '../../models/workspace.dart';
import '../../services/api_exception.dart';
import '../../services/auth_service.dart';
import '../../services/review_service.dart';
import '../../services/workspace_service.dart';
import '../../theme/app_dimensions.dart';
import '../../widgets/shared/app_banner.dart';
import '../../widgets/shared/app_button.dart';
import '../../widgets/shared/app_dropdown.dart';
import '../../widgets/shared/circle_icon_button.dart';
import '../../widgets/shared/clo_multi_select.dart';
import '../../widgets/shared/comment_widgets.dart';
import '../../widgets/shared/confirm_dialog.dart';
import '../../widgets/shared/editor_toolbar.dart';
import '../../widgets/shared/footer_bar.dart';
import '../../widgets/shared/footer_messages.dart';
import '../../widgets/shared/headers.dart';
import '../../widgets/shared/section_card.dart';
import '../../widgets/shared/segment_tabs.dart';
import '../../widgets/shared/state_views.dart';
import '../../widgets/teacher/question_editor_widgets.dart';
import '../../widgets/teacher/question_images.dart';
import 'question_form.dart';
import 'question_view.dart';

// What the workspace should do after the editor closes.
class EditorOutcome {
  const EditorOutcome({this.savedItemId, this.remove = false});

  final int? savedItemId;
  // The bin was tapped: remove the edited question.
  final bool remove;
}

// An image chosen on this device, uploaded when the question is saved.
class _NewImage {
  _NewImage(this.name, this.bytes);

  final String name;
  final Uint8List bytes;
}

// "Create Question": writes a new question or a new revision of a saved one.
class QuestionEditorScreen extends StatefulWidget {
  const QuestionEditorScreen({
    super.key,
    required this.auth,
    required this.service,
    required this.workspace,
    required this.placement,
    this.item,
    this.assignmentId,
  });

  // Reads the Director's comments and delivers new ones live.
  final AuthService auth;
  final WorkspaceService service;
  final Workspace workspace;
  // "MAIN" or "EXTRA"; only used for a new question.
  final String placement;
  // Null for a new question.
  final WorkspaceItem? item;
  // The assigned Full Paper position a new question fills.
  final int? assignmentId;

  @override
  State<QuestionEditorScreen> createState() {
    return _QuestionEditorScreenState();
  }
}

class _QuestionEditorScreenState extends State<QuestionEditorScreen> {
  late final QuestionForm _form;
  late final ImageStore _store;
  late final String _opened;

  // These change while saving, so a retry continues where it stopped.
  late String _rowVersion;
  int? _itemId;
  int? _questionVersionId;
  List<QuestionAttachment> _saved = [];

  final Set<int> _removedImages = <int>{};
  final List<_NewImage> _newImages = [];
  // Parts taken off the form; their text boxes are released with the screen.
  final List<PartForm> _dropped = [];

  int _tab = 0;

  // Review comments on this question (only a saved question has any).
  late final ReviewService _reviews;
  List<FeedbackComment> _comments = [];
  bool _commentsLoading = false;
  String? _commentsError;
  bool _saving = false;
  bool _conflict = false;
  String? _error;
  String? _notice;

  @override
  void initState() {
    super.initState();
    _store = ImageStore(widget.service);
    _reviews = ReviewService(client: widget.auth.client);
    widget.auth.live.addReceivedListener(_onLive);
    widget.auth.live.addReconnectedListener(_loadComments);
    _rowVersion = widget.workspace.rowVersion;
    final WorkspaceItem? item = widget.item;
    if (item == null) {
      _form = QuestionForm();
    } else {
      _form = QuestionForm.from(item);
      _itemId = item.paperItemId;
      _questionVersionId = item.questionVersionId;
      _saved = item.attachments;
      _loadImages();
      _loadComments();
    }
    _opened = _form.snapshot();
  }

  @override
  void dispose() {
    widget.auth.live.removeReceivedListener(_onLive);
    widget.auth.live.removeReconnectedListener(_loadComments);
    _form.dispose();
    for (final PartForm part in _dropped) {
      part.dispose();
    }
    super.dispose();
  }

  // A new comment pushed by the server refreshes this tab.
  void _onLive(AppNotification item) {
    if (item.eventType == 'NEW_COMMENT') {
      _loadComments();
    }
  }

  Future<void> _loadComments() async {
    final int? itemId = _itemId;
    if (itemId == null) {
      return;
    }
    setState(() {
      _commentsLoading = true;
      _commentsError = null;
    });
    try {
      final List<FeedbackComment> all = await _reviews.comments(
        widget.workspace.paperVersionId,
      );
      final List<FeedbackComment> mine = [];
      for (final FeedbackComment comment in all) {
        if (comment.paperItemId == itemId) {
          mine.add(comment);
        }
      }
      if (mounted) {
        setState(() {
          _comments = mine;
          _commentsLoading = false;
        });
      }
    } on ApiException catch (error) {
      if (mounted) {
        setState(() {
          _commentsError = error.message;
          _commentsLoading = false;
        });
      }
    }
  }

  // "OK" on feedback tells the Director it was read.
  Future<void> _acknowledge(FeedbackComment comment) async {
    try {
      await _reviews.resolve(
        widget.workspace.paperVersionId,
        comment.commentId,
      );
      await _loadComments();
    } on ApiException catch (error) {
      if (mounted) {
        setState(() {
          _commentsError = error.message;
        });
      }
    }
  }

  // The Comments tab: Director feedback on this question.
  List<Widget> _commentsTab() {
    if (_itemId == null) {
      return const [
        EmptyState(
          icon: Icons.chat_bubble_outline,
          title: 'Comments',
          message: 'Save this question to receive review comments on it.',
        ),
      ];
    }
    final String? failure = _commentsError;
    if (failure != null) {
      return [ErrorState(message: failure, onRetry: _loadComments)];
    }
    if (_commentsLoading && _comments.isEmpty) {
      return const [LoadingView()];
    }
    if (_comments.isEmpty) {
      return const [
        EmptyState(
          icon: Icons.chat_bubble_outline,
          title: 'No comments',
          message: 'Comments from the Director on this question appear here.',
        ),
      ];
    }
    final int? myId = widget.auth.session.info?.userId;
    final List<Widget> tiles = [];
    for (final FeedbackComment comment in _comments) {
      VoidCallback? acknowledge;
      if (!comment.isResolved && comment.authorUserId != myId) {
        acknowledge = () {
          _acknowledge(comment);
        };
      }
      String when = 'Resolved';
      if (!comment.isResolved) {
        when = 'Open';
      }
      tiles.add(
        CommentTile(
          author: comment.authorName,
          roleAndTime: when,
          text: comment.text,
          onAcknowledge: acknowledge,
        ),
      );
    }
    return tiles;
  }

  Future<void> _loadImages() async {
    final bool added = await _store.load(_saved);
    if (added && mounted) {
      setState(() {});
    }
  }

  bool get _changed {
    return _form.snapshot() != _opened ||
        _removedImages.isNotEmpty ||
        _newImages.isNotEmpty;
  }

  Future<bool> _mayDiscard() async {
    if (!_changed) {
      return true;
    }
    return showConfirmDialog(
      context,
      ConfirmDialog(
        title: 'Discard your changes?',
        message: 'What you typed here has not been saved.',
        confirmLabel: 'Discard',
        destructive: true,
        onConfirm: (String comment) async {
          return null;
        },
      ),
    );
  }

  Future<void> _leave() async {
    if (_saving) {
      return;
    }
    final bool leave = await _mayDiscard();
    if (leave && mounted) {
      Navigator.pop(context);
    }
  }

  // The bin in the header.
  Future<void> _bin() async {
    if (widget.item == null) {
      await _leave();
      return;
    }
    final bool leave = await _mayDiscard();
    if (leave && mounted) {
      Navigator.pop(context, const EditorOutcome(remove: true));
    }
  }

  // ---------- Saving ----------

  Future<void> _save() async {
    final String? problem = _form.problem();
    if (problem != null) {
      setState(() {
        _error = problem;
      });
      return;
    }
    setState(() {
      _saving = true;
      _error = null;
      _notice = null;
      _conflict = false;
    });
    bool questionSaved = false;
    try {
      final int version = widget.workspace.paperVersionId;
      final Map<String, dynamic> body = _form.request(
        _rowVersion,
        widget.placement,
      );
      final int? assignment = widget.assignmentId;
      if (_itemId == null && assignment != null) {
        body['questionAssignmentId'] = assignment;
      }
      final DraftChange change = await widget.service.saveQuestion(
        version,
        _itemId,
        body,
      );
      questionSaved = true;
      _rowVersion = change.rowVersion;
      _itemId = change.paperItemId ?? _itemId;
      if (_removedImages.isNotEmpty || _newImages.isNotEmpty) {
        await _saveImages(version);
      }
      if (mounted) {
        Navigator.pop(context, EditorOutcome(savedItemId: _itemId));
      }
    } on ApiException catch (error) {
      if (!mounted) {
        return;
      }
      String message = error.message;
      if (questionSaved) {
        message = 'The question was saved, but an image was not: $message';
      }
      setState(() {
        _saving = false;
        _error = message;
        _conflict = error.code == 'VERSION_CONFLICT';
      });
    }
  }

  // Saving a question copies its images to the new revision under new ids, so
  // removals are matched again before they are sent.
  Future<void> _saveImages(int version) async {
    final int? itemId = _itemId;
    if (itemId == null) {
      return;
    }
    final Workspace latest = await widget.service.load(version);
    final WorkspaceItem? item = latest.item(itemId);
    if (item == null) {
      return;
    }
    final Set<int> removals = <int>{};
    for (final QuestionAttachment before in _saved) {
      if (!_removedImages.contains(before.attachmentId)) {
        continue;
      }
      for (final QuestionAttachment now in item.attachments) {
        if (now.displayOrder == before.displayOrder &&
            now.fileName == before.fileName) {
          removals.add(now.attachmentId);
        }
      }
    }
    _saved = item.attachments;
    _questionVersionId = item.questionVersionId;
    _removedImages.clear();
    _removedImages.addAll(removals);
    _rowVersion = latest.rowVersion;
    for (final int id in removals) {
      final DraftChange change = await widget.service.removeImage(
        version,
        id,
        _rowVersion,
      );
      _rowVersion = change.rowVersion;
      _removedImages.remove(id);
    }
    while (_newImages.isNotEmpty) {
      final _NewImage image = _newImages.first;
      final DraftChange change = await widget.service.addImage(
        version,
        itemId,
        image.name,
        image.bytes,
        _rowVersion,
      );
      _rowVersion = change.rowVersion;
      _newImages.removeAt(0);
    }
  }

  // After "someone else changed this draft": take the new row version but
  // keep what was typed.
  Future<void> _getLatest() async {
    try {
      final Workspace latest = await widget.service.load(
        widget.workspace.paperVersionId,
      );
      if (!mounted) {
        return;
      }
      final int? itemId = _itemId;
      WorkspaceItem? item;
      if (itemId != null) {
        item = latest.item(itemId);
      }
      bool stillAssigned = widget.assignmentId == null || itemId != null;
      for (final QuestionAssignment assignment in latest.assignments) {
        if (assignment.assignmentId == widget.assignmentId &&
            assignment.isMine) {
          stillAssigned = true;
        }
      }
      setState(() {
        _conflict = false;
        _error = null;
        _rowVersion = latest.rowVersion;
        _notice = 'Your text is kept. Save again to apply it.';
        if (!latest.isEditable) {
          _error = 'This draft can no longer be changed.';
          _notice = null;
        } else if (!stillAssigned) {
          _error = 'This question is no longer assigned to you.';
          _notice = null;
        } else if (itemId != null && item == null) {
          _error = 'Someone else removed this question.';
          _notice = null;
        } else if (item != null) {
          if (item.questionVersionId != _questionVersionId) {
            _notice =
                'Someone else changed this question. Saving now replaces '
                'their change with yours.';
          }
          _questionVersionId = item.questionVersionId;
          _saved = item.attachments;
          _removedImages.clear();
        }
      });
      await _loadImages();
    } on ApiException catch (error) {
      if (mounted) {
        setState(() {
          _error = error.message;
        });
      }
    }
  }

  // ---------- Tools ----------

  Future<void> _useTool(EditorTool tool, TextEditingController target) async {
    if (tool == EditorTool.paste) {
      final ClipboardData? data = await Clipboard.getData(Clipboard.kTextPlain);
      final String? copied = data?.text;
      if (copied != null && mounted) {
        setState(() {
          target.text = '${target.text}$copied';
        });
      }
    } else if (tool == EditorTool.image) {
      await _chooseImage();
    }
  }

  Future<void> _chooseImage() async {
    final PlatformFile? file = await FilePicker.pickFile(
      type: FileType.custom,
      allowedExtensions: ['png', 'jpg', 'jpeg', 'webp'],
    );
    if (file == null || !mounted) {
      return;
    }
    final Uint8List bytes = await file.readAsBytes();
    if (!mounted) {
      return;
    }
    setState(() {
      if (bytes.length > WorkspaceService.maxImageBytes) {
        _error = 'Question images must be 5 MB or smaller.';
      } else {
        _error = null;
        _newImages.add(_NewImage(file.name, bytes));
      }
    });
  }

  // The images of the whole question (partKey null) or of one saved part.
  Widget? _images(int? partKey) {
    final List<QuestionImage> images = [];
    final bool simple = widget.item?.isSimple ?? false;
    for (final QuestionAttachment file in _saved) {
      int? owner = file.partKey;
      if (simple) {
        owner = null;
      }
      if (owner != partKey || _removedImages.contains(file.attachmentId)) {
        continue;
      }
      VoidCallback? remove;
      if (widget.workspace.isSetter) {
        remove = () {
          setState(() {
            _removedImages.add(file.attachmentId);
          });
        };
      }
      images.add(
        QuestionImage(file.fileName, _store.of(file.url), onRemove: remove),
      );
    }
    if (partKey == null) {
      for (final _NewImage image in _newImages) {
        images.add(
          QuestionImage(
            image.name,
            image.bytes,
            onRemove: () {
              setState(() {
                _newImages.remove(image);
              });
            },
          ),
        );
      }
    }
    if (images.isEmpty) {
      return null;
    }
    return QuestionImages(images: images);
  }

  // ---------- Parts ----------

  void _addPart() {
    setState(() {
      final PartForm part = PartForm(
        topicId: _form.topicId,
        difficulty: _form.difficulty,
      );
      // The first part takes over the marks already typed.
      if (_form.parts.isEmpty) {
        part.marks.text = _form.marks.text;
        _form.marks.clear();
      }
      _form.parts.add(part);
    });
  }

  void _addSubPart(PartForm parent) {
    setState(() {
      final PartForm part = PartForm(
        topicId: parent.topicId ?? _form.topicId,
        difficulty: parent.difficulty ?? _form.difficulty,
        cloIds: Set<int>.of(parent.cloIds),
      );
      if (parent.subParts.isEmpty) {
        part.marks.text = parent.marks.text;
        parent.marks.clear();
        parent.cloIds = <int>{};
      }
      parent.subParts.add(part);
    });
  }

  void _removePart(List<PartForm> list, PartForm part) {
    setState(() {
      list.remove(part);
      _dropped.add(part);
    });
  }

  void _movePart(List<PartForm> list, int from, int to) {
    setState(() {
      final PartForm part = list.removeAt(from);
      list.insert(to, part);
    });
  }

  List<DropdownOption<int>> _topicOptions() {
    final List<DropdownOption<int>> options = [];
    for (final topic in widget.workspace.topics) {
      options.add(DropdownOption<int>(topic.topicId, topic.title));
    }
    return options;
  }

  List<CloOption> _cloOptions() {
    final List<CloOption> options = [];
    for (final WorkspaceClo clo in widget.workspace.clos) {
      options.add(CloOption(clo.examCloId, clo.code, clo.statement));
    }
    return options;
  }

  List<Widget> _partCards(List<PartForm> list, int level) {
    final List<Widget> cards = [];
    for (int index = 0; index < list.length; index++) {
      cards.add(_partCard(list, level, index));
    }
    return cards;
  }

  Widget _partCard(List<PartForm> list, int level, int index) {
    final PartForm part = list[index];
    final bool locked = _form.structureLocked;
    final bool grouped = part.subParts.isNotEmpty;
    String name = 'Part';
    if (level > 0) {
      name = 'Sub Part';
    }
    VoidCallback? remove;
    VoidCallback? up;
    VoidCallback? down;
    if (!locked) {
      remove = () {
        _removePart(list, part);
      };
      if (index > 0) {
        up = () {
          _movePart(list, index, index - 1);
        };
      }
      if (index < list.length - 1) {
        down = () {
          _movePart(list, index, index + 1);
        };
      }
    }
    VoidCallback? addSub;
    if (level == 0 && !locked) {
      addSub = () {
        _addSubPart(part);
      };
    }
    String label = '$name ${QuestionForm.partLabel(level, index)}';
    if (grouped) {
      label = '$label · ${marksText(part.total)} marks';
    }
    Widget? images;
    final int? key = part.savedKey;
    if (key != null) {
      images = _images(key);
    }
    return QuestionPartEditor(
      key: ObjectKey(part),
      label: label,
      onDelete: remove,
      onMoveUp: up,
      onMoveDown: down,
      onAddSubPart: addSub,
      subParts: _partCards(part.subParts, level + 1),
      fields: QuestionFields(
        showScoring: !grouped,
        topics: _topicOptions(),
        topicId: part.topicId,
        onTopicChanged: (int? value) {
          setState(() {
            part.topicId = value;
          });
        },
        clos: _cloOptions(),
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
          _useTool(tool, part.text);
        },
        images: images,
      ),
    );
  }

  // ---------- Page ----------

  List<Widget> _questionTab() {
    final bool split = _form.parts.isNotEmpty;
    final Set<EditorTool> tools = {EditorTool.paste};
    // Only the setter attaches images.
    if (widget.workspace.isSetter) {
      tools.add(EditorTool.image);
    }
    final List<Widget> list = [];
    if (_form.structureLocked) {
      list.add(
        const AppBanner(
          message:
              'A part has an image, so parts cannot be added, removed or '
              'reordered.',
          tone: BannerTone.caution,
        ),
      );
      list.add(const SizedBox(height: AppSpacing.md));
    }
    list.add(
      SectionCard(
        padding: const EdgeInsets.all(AppSpacing.md),
        child: QuestionFields(
          topics: _topicOptions(),
          topicId: _form.topicId,
          onTopicChanged: (int? value) {
            setState(() {
              _form.topicId = value;
            });
          },
          clos: _cloOptions(),
          selectedCloIds: _form.cloIds,
          onClosChanged: (Set<int> value) {
            setState(() {
              _form.cloIds = value;
            });
          },
          difficulty: _form.difficulty,
          onDifficultyChanged: (String value) {
            setState(() {
              _form.difficulty = value;
            });
          },
          marksController: _form.marks,
          totalLabel: marksText(_form.total),
          marksFromParts: split,
          onMarksChanged: (String value) {
            setState(() {});
          },
          textController: _form.text,
          enabledTools: tools,
          onTool: (EditorTool tool) {
            _useTool(tool, _form.text);
          },
          images: _images(null),
        ),
      ),
    );
    for (final Widget card in _partCards(_form.parts, 0)) {
      list.add(const SizedBox(height: AppSpacing.md));
      list.add(card);
    }
    if (!_form.structureLocked) {
      list.add(const SizedBox(height: AppSpacing.md));
      list.add(DashedAddButton(label: 'Add Part', onPressed: _addPart));
    }
    return list;
  }

  // The error, the way out of a stale save and any note.
  List<Widget> _messages() {
    final List<Widget> messages = [];
    final String? error = _error;
    if (error != null) {
      messages.add(AppBanner(message: error, tone: BannerTone.error));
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
    final String? notice = _notice;
    if (notice != null) {
      messages.add(AppBanner(message: notice, tone: BannerTone.info));
    }
    return messages;
  }

  @override
  Widget build(BuildContext context) {
    String title = 'Create Question';
    if (widget.item != null) {
      title = 'Edit Question';
    }
    final List<Widget> actions = [];
    final bool canRemove = widget.item == null || widget.workspace.isSetter;
    if (canRemove) {
      actions.add(
        CircleIconButton(
          icon: Icons.delete_outline,
          tooltip: 'Remove question',
          onPressed: _bin,
        ),
      );
    }
    List<Widget> content = _commentsTab();
    if (_tab == 0) {
      content = _questionTab();
    }
    return PopScope(
      // The back gesture asks before dropping unsaved text.
      canPop: false,
      onPopInvokedWithResult: (bool didPop, Object? result) {
        if (!didPop) {
          _leave();
        }
      },
      child: Scaffold(
        body: SafeArea(
          child: Column(
            children: [
              ScreenHeader(title: title, onBack: _leave, actions: actions),
              UnderlineTabs(
                labels: const ['Question', 'Comments'],
                selectedIndex: _tab,
                onSelected: (int index) {
                  setState(() {
                    _tab = index;
                  });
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
              FooterMessages(children: _messages()),
              FooterBar(
                label: 'Save Changes',
                busy: _saving,
                onPressed: _save,
                secondaryLabel: 'Cancel',
                onSecondary: _leave,
              ),
            ],
          ),
        ),
      ),
    );
  }
}
