import 'package:material_ui/material_ui.dart';

import '../../models/course_exam.dart';
import '../../models/workspace.dart';
import '../../services/workspace_service.dart';
import '../../theme/app_dimensions.dart';
import '../../widgets/shared/app_banner.dart';
import '../../widgets/shared/headers.dart';
import '../../widgets/shared/state_views.dart';
import '../../widgets/shared/status_badge.dart';
import '../../widgets/teacher/paper_info_card.dart';
import '../../widgets/teacher/question_card.dart';
import 'question_view.dart';

// A read-only view of the Full Paper while drafting. The printable PDF exists
// only after approval.
class DraftPreviewScreen extends StatefulWidget {
  const DraftPreviewScreen({
    super.key,
    required this.service,
    required this.workspace,
    required this.exam,
  });

  final WorkspaceService service;
  final Workspace workspace;
  final CourseExam exam;

  @override
  State<DraftPreviewScreen> createState() {
    return _DraftPreviewScreenState();
  }
}

class _DraftPreviewScreenState extends State<DraftPreviewScreen> {
  late final ImageStore _images;

  @override
  void initState() {
    super.initState();
    _images = ImageStore(widget.service);
    _loadImages();
  }

  Future<void> _loadImages() async {
    for (final WorkspaceItem item in widget.workspace.mainItems) {
      final bool added = await _images.load(item.attachments);
      if (!mounted) {
        return;
      }
      if (added) {
        setState(() {});
      }
    }
  }

  @override
  Widget build(BuildContext context) {
    final Workspace workspace = widget.workspace;
    final CourseExam exam = widget.exam;
    final List<Widget> list = [
      const AppBanner(
        message:
            'Draft preview. The printable paper is created after approval.',
        tone: BannerTone.info,
      ),
      const SizedBox(height: AppSpacing.md),
      PaperInfoCard(
        courseCode: workspace.courseCode,
        statusLabel: 'Draft',
        statusTone: StatusTone.info,
        title: workspace.courseTitle,
        examLine:
            '${exam.examType} Exam • ${exam.sessionName} • '
            '${marksText(workspace.mainMarks)}/'
            '${marksText(workspace.requiredMarks)} Marks',
        preparedBy: exam.setterName ?? 'No setter',
        deadline: exam.dueAtLocal ?? 'No deadline yet',
      ),
    ];
    final List<PaperPosition> positions = workspace.fullPaper();
    if (positions.isEmpty) {
      list.add(const SizedBox(height: AppSpacing.md));
      list.add(
        const EmptyState(
          title: 'No questions yet',
          message: 'Questions of the Full Paper appear here.',
        ),
      );
    }
    for (int index = 0; index < positions.length; index++) {
      final WorkspaceItem? item = positions[index].item;
      list.add(const SizedBox(height: AppSpacing.md));
      if (item == null) {
        final String teacher = positions[index].assignment?.teacherName ?? '';
        list.add(
          AssignedQuestionCard(
            numberLabel: 'Q${index + 1}',
            teacherName: teacher,
            note: 'Not written yet.',
          ),
        );
        continue;
      }
      list.add(
        QuestionCard(
          numberLabel: 'Q${index + 1}',
          content: questionContent(item),
          author: item.authorName,
          media: _images.view(item),
        ),
      );
    }
    return Scaffold(
      body: SafeArea(
        child: Column(
          children: [
            ScreenHeader(
              title: 'Paper Preview',
              subtitle: workspace.courseTitle,
              onBack: () {
                Navigator.pop(context);
              },
            ),
            Expanded(
              child: ListView(
                padding: const EdgeInsets.all(AppSpacing.screen),
                children: list,
              ),
            ),
          ],
        ),
      ),
    );
  }
}
