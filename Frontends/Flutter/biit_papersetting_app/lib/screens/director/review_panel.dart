import 'package:material_ui/material_ui.dart';

import '../../models/review.dart';
import '../../models/workspace.dart';
import '../../services/api_exception.dart';
import '../../services/auth_service.dart';
import '../../services/review_service.dart';
import '../../services/workspace_service.dart';
import '../../theme/app_dimensions.dart';
import '../../widgets/director/review_question_card.dart';
import '../../widgets/shared/app_banner.dart';
import '../../widgets/shared/app_button.dart';
import '../../widgets/shared/bottom_sheet_frame.dart';
import '../../widgets/shared/comment_widgets.dart';
import '../../widgets/shared/confirm_dialog.dart';
import '../../widgets/shared/segment_tabs.dart';
import '../../widgets/shared/state_views.dart';
import '../teacher/question_form.dart';
import '../teacher/question_view.dart';

// "Review Paper": the Director's (or Acting Director's) view of a submitted
// paper. Questions can be commented on or edited; the paper is approved or
// sent back with a reason. Closes with true after a decision.
class ReviewPanel extends StatefulWidget {
  const ReviewPanel({super.key, required this.auth, required this.item});

  final AuthService auth;
  final ReviewQueueItem item;

  @override
  State<ReviewPanel> createState() {
    return _ReviewPanelState();
  }
}

class _ReviewPanelState extends State<ReviewPanel> {
  late final ReviewService _reviews;
  late final WorkspaceService _drafts;
  late final ImageStore _images;

  SubmissionDetail? _submission;
  Workspace? _workspace;
  List<FeedbackComment> _comments = [];
  String? _error;
  // 0 is the Full Paper, 1 the Extra Questions.
  int _tab = 0;
  // The question being edited or commented, with its mode.
  int? _openItemId;
  ReviewCardMode _mode = ReviewCardMode.viewing;
  final TextEditingController _text = TextEditingController();
  bool _busy = false;
  String? _cardError;
  // Set after an edit: the revision is new and its CLO checks start again.
  String? _notice;

  @override
  void initState() {
    super.initState();
    _reviews = ReviewService(client: widget.auth.client);
    _drafts = WorkspaceService(client: widget.auth.client);
    _images = ImageStore(_drafts);
    _load();
  }

  @override
  void dispose() {
    _text.dispose();
    super.dispose();
  }

  Future<void> _load() async {
    setState(() {
      _error = null;
    });
    try {
      final SubmissionDetail submission = await _reviews.submission(
        widget.item.submissionId,
      );
      final int versionId = submission.latestReviewVersionId;
      final Workspace workspace = await _drafts.load(versionId);
      final List<FeedbackComment> comments = await _reviews.comments(versionId);
      if (!mounted) {
        return;
      }
      setState(() {
        _submission = submission;
        _workspace = workspace;
        _comments = comments;
      });
      await _loadImages(workspace);
    } on ApiException catch (error) {
      if (mounted) {
        setState(() {
          _error = error.message;
        });
      }
    }
  }

  Future<void> _loadImages(Workspace workspace) async {
    bool added = false;
    for (final WorkspaceItem item in [
      ...workspace.mainItems,
      ...workspace.extraItems,
    ]) {
      if (await _images.load(item.attachments)) {
        added = true;
      }
    }
    if (added && mounted) {
      setState(() {});
    }
  }

  Future<void> _reloadComments() async {
    final SubmissionDetail? submission = _submission;
    if (submission == null) {
      return;
    }
    try {
      final List<FeedbackComment> comments = await _reviews.comments(
        submission.latestReviewVersionId,
      );
      if (mounted) {
        setState(() {
          _comments = comments;
        });
      }
    } on ApiException {
      // The old list stays on screen.
    }
  }

  // The paper can still be decided only while it waits for review.
  bool get _open {
    final String status = _submission?.paperStatus ?? '';
    return status == 'SUBMITTED' || status == 'HOD_REVIEWED';
  }

  // ---------- One question ----------

  Future<void> _start(WorkspaceItem item, ReviewCardMode mode) async {
    final SubmissionDetail? submission = _submission;
    if (submission == null || _busy) {
      return;
    }
    setState(() {
      _openItemId = item.paperItemId;
      _mode = mode;
      _cardError = null;
      _text.text = '';
      if (mode == ReviewCardMode.editing) {
        _text.text = item.fullText;
      }
    });
    // Opening a question to comment or edit counts as viewing it.
    try {
      await _reviews.markViewed(
        submission.latestReviewVersionId,
        item.paperItemId,
      );
    } on ApiException {
      // Viewing is only a record; the review goes on.
    }
  }

  void _cancel() {
    setState(() {
      _openItemId = null;
      _mode = ReviewCardMode.viewing;
      _cardError = null;
      _text.text = '';
    });
  }

  Future<void> _sendComment(WorkspaceItem item) async {
    final SubmissionDetail? submission = _submission;
    final String text = _text.text.trim();
    if (submission == null) {
      return;
    }
    if (text.isEmpty) {
      setState(() {
        _cardError = 'Write the comment first.';
      });
      return;
    }
    setState(() {
      _busy = true;
      _cardError = null;
    });
    try {
      await _reviews.addComment(
        submission.latestReviewVersionId,
        item.paperItemId,
        text,
      );
      await _reloadComments();
      if (mounted) {
        setState(() {
          _busy = false;
          _openItemId = null;
          _mode = ReviewCardMode.viewing;
          _text.text = '';
        });
      }
    } on ApiException catch (error) {
      if (mounted) {
        setState(() {
          _busy = false;
          _cardError = error.message;
        });
      }
    }
  }

  // Saving an edit asks for the reason first; it is stored with the revision.
  Future<void> _saveEdit(WorkspaceItem item) async {
    final SubmissionDetail? submission = _submission;
    final Workspace? workspace = _workspace;
    if (submission == null || workspace == null) {
      return;
    }
    final String text = _text.text.trim();
    if (text.isEmpty) {
      setState(() {
        _cardError = 'The question cannot be empty.';
      });
      return;
    }
    if (text == item.fullText.trim()) {
      _cancel();
      return;
    }
    final QuestionForm form = QuestionForm.from(item);
    form.text.text = text;
    final Map<String, dynamic> body = form.request(
      workspace.rowVersion,
      item.placement,
    );
    form.dispose();
    final bool saved = await showConfirmDialog(
      context,
      ConfirmDialog(
        title: 'Save your edit?',
        message:
            'Your edit creates a new revision of this paper. The teacher and '
            'the HOD will see it, and the CLO checks start again.',
        confirmLabel: 'Save edit',
        commentLabel: 'Reason for the edit',
        commentHint: 'Why is this question being changed?',
        onConfirm: (String reason) async {
          try {
            await _reviews.editQuestion(
              submission.submissionId,
              submission.latestReviewVersionId,
              item.paperItemId,
              body,
              reason,
            );
            return null;
          } on ApiException catch (error) {
            return error.message;
          }
        },
      ),
    );
    if (!saved || !mounted) {
      return;
    }
    setState(() {
      _openItemId = null;
      _mode = ReviewCardMode.viewing;
      _text.text = '';
      _notice =
          'Your edit made a new revision. Its CLO checks must be repeated '
          'before the paper can be approved.';
    });
    await _load();
  }

  Future<void> _resolve(FeedbackComment comment) async {
    final SubmissionDetail? submission = _submission;
    if (submission == null) {
      return;
    }
    try {
      await _reviews.resolve(
        submission.latestReviewVersionId,
        comment.commentId,
      );
      await _reloadComments();
    } on ApiException catch (error) {
      if (mounted) {
        setState(() {
          _cardError = error.message;
        });
      }
    }
  }

  // ---------- Decision ----------

  Future<bool> _decide(bool approve, String feedback) async {
    final SubmissionDetail? submission = _submission;
    if (submission == null) {
      return false;
    }
    await _reviews.decide(
      submission.submissionId,
      submission.latestReviewVersionId,
      approve,
      feedback,
    );
    return true;
  }

  Future<void> _approve() async {
    final bool done = await showConfirmDialog(
      context,
      ConfirmDialog(
        title: 'Approve this paper?',
        message: 'Confirm that this paper is ready to be approved.',
        helper: 'You can cancel to continue reviewing.',
        confirmLabel: 'Confirm',
        onConfirm: (String comment) async {
          try {
            await _decide(true, '');
            return null;
          } on ApiException catch (error) {
            return error.message;
          }
        },
      ),
    );
    if (done && mounted) {
      Navigator.pop(context, true);
    }
  }

  Future<void> _requestChanges() async {
    final bool done = await showConfirmDialog(
      context,
      ConfirmDialog(
        title: 'Request changes',
        message: 'Explain what needs to be updated in this paper.',
        helper: 'Your feedback will be shared with the teacher.',
        confirmLabel: 'Send comment',
        destructive: true,
        commentLabel: 'Comment on paper',
        commentHint: 'Describe the changes required...',
        onConfirm: (String comment) async {
          try {
            await _decide(false, comment);
            return null;
          } on ApiException catch (error) {
            return error.message;
          }
        },
      ),
    );
    if (done && mounted) {
      Navigator.pop(context, true);
    }
  }

  // ---------- Cards ----------

  List<Widget> _feedbackFor(WorkspaceItem item) {
    final int? myId = widget.auth.session.info?.userId;
    final DateTime now = DateTime.now().toUtc();
    final List<Widget> widgets = [];
    for (final FeedbackComment comment in _comments) {
      if (comment.paperItemId != item.paperItemId) {
        continue;
      }
      widgets.add(const SizedBox(height: AppSpacing.md));
      String when = ageText(comment.createdAt, now);
      if (comment.isResolved) {
        when = '$when • Resolved';
      }
      widgets.add(
        CommentTile(
          author: comment.authorName,
          roleAndTime: when,
          text: comment.text,
        ),
      );
      for (final FeedbackComment reply in comment.replies) {
        widgets.add(
          CommentTile(
            author: reply.authorName,
            roleAndTime: ageText(reply.createdAt, now),
            text: reply.text,
          ),
        );
      }
      if (!comment.isResolved && comment.authorUserId == myId && _open) {
        widgets.add(
          TextLinkButton(
            label: 'Mark resolved',
            onPressed: () {
              _resolve(comment);
            },
          ),
        );
      }
    }
    return widgets;
  }

  Widget _card(WorkspaceItem item, String number) {
    final bool active = _openItemId == item.paperItemId;
    ReviewCardMode mode = ReviewCardMode.viewing;
    if (active) {
      mode = _mode;
    }
    VoidCallback? comment;
    VoidCallback? edit;
    if (_open && !active) {
      comment = () {
        _start(item, ReviewCardMode.commenting);
      };
      edit = () {
        _start(item, ReviewCardMode.editing);
      };
    }
    VoidCallback? send;
    VoidCallback? save;
    if (active) {
      send = () {
        _sendComment(item);
      };
      save = () {
        _saveEdit(item);
      };
    }
    return ReviewQuestionCard(
      numberLabel: number,
      content: questionContent(item),
      createdBy: item.authorName,
      mode: mode,
      onComment: comment,
      onEdit: edit,
      editController: _text,
      commentController: _text,
      onCancelEdit: _cancel,
      onSaveEdit: save,
      onSendComment: send,
      busy: _busy,
      errorText: active ? _cardError : null,
      media: _images.view(item),
      feedback: _feedbackFor(item),
    );
  }

  @override
  Widget build(BuildContext context) {
    final String course =
        '${widget.item.courseCode} ${widget.item.courseTitle}';
    final String? failure = _error;
    final Workspace? workspace = _workspace;
    final SubmissionDetail? submission = _submission;
    if (failure != null) {
      return BottomSheetFrame(
        title: 'Review Paper',
        subtitle: course,
        children: [ErrorState(message: failure, onRetry: _load)],
      );
    }
    if (workspace == null || submission == null) {
      return BottomSheetFrame(
        title: 'Review Paper',
        subtitle: course,
        children: const [LoadingView()],
      );
    }

    final List<Widget> children = [];
    final String? notice = _notice;
    if (notice != null) {
      children.add(AppBanner(message: notice, tone: BannerTone.info));
      children.add(const SizedBox(height: AppSpacing.md));
    }
    if (!_open) {
      children.add(
        const AppBanner(
          message: 'This paper has already been decided.',
          tone: BannerTone.info,
        ),
      );
      children.add(const SizedBox(height: AppSpacing.md));
    }
    children.add(
      FilledToggle(
        labels: const ['Full Paper', 'Extra Questions'],
        selectedIndex: _tab,
        onSelected: (int index) {
          setState(() {
            _tab = index;
          });
        },
      ),
    );
    children.add(const SizedBox(height: AppSpacing.md));

    List<WorkspaceItem> shown = workspace.mainItems;
    if (_tab == 1) {
      shown = workspace.extraItems;
    }
    String count = '${shown.length} questions';
    if (shown.length == 1) {
      count = '1 question';
    }
    if (_tab == 0) {
      count =
          '$count · ${marksText(workspace.mainMarks)} marks '
          '(required ${marksText(workspace.requiredMarks)})';
    }
    children.add(Text(count));
    children.add(const SizedBox(height: AppSpacing.md));
    if (shown.isEmpty) {
      children.add(
        const EmptyState(
          title: 'No questions here',
          message: 'This tab has no questions.',
        ),
      );
    }
    for (int index = 0; index < shown.length; index++) {
      children.add(_card(shown[index], 'Q${index + 1}'));
    }

    return BottomSheetFrame(
      title: 'Review Paper',
      subtitle: '$course · Submitted by ${submission.submittedBy}',
      footer: ReviewActionBar(
        onRequestChanges: _open ? _requestChanges : null,
        onApprove: _open ? _approve : null,
      ),
      children: children,
    );
  }
}
