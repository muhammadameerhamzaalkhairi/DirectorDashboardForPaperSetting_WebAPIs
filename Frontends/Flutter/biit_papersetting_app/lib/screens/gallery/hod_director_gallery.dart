import 'package:material_ui/material_ui.dart';

import '../../widgets/director/course_teachers_card.dart';
import '../../widgets/director/handover_form_sheet.dart';
import '../../widgets/director/handover_widgets.dart';
import '../../widgets/director/review_question_card.dart';
import '../../widgets/hod/clo_rule_list.dart';
import '../../widgets/hod/setter_assignment_form.dart';
import '../../widgets/shared/app_button.dart';
import '../../widgets/shared/bottom_sheet_frame.dart';
import '../../widgets/shared/gallery_layout.dart';
import '../../widgets/shared/segment_tabs.dart';
import '../../widgets/shared/state_views.dart';
import 'gallery_sample_data.dart';

// Gallery part for the HOD widgets.
class HodGallery extends StatefulWidget {
  const HodGallery({super.key});

  @override
  State<HodGallery> createState() {
    return _HodGalleryState();
  }
}

class _HodGalleryState extends State<HodGallery> {
  // Choices of the two exams: index 0 is Mid Term, index 1 is Final Term.
  final List<int?> _teachers = [null, null];
  final List<Set<int>> _clos = [<int>{}, <int>{}];

  ExamAssignment _exam(int index, String label) {
    return ExamAssignment(
      examLabel: label,
      teachers: sampleTeachers,
      teacherId: _teachers[index],
      clos: sampleClos,
      cloIds: _clos[index],
    );
  }

  @override
  Widget build(BuildContext context) {
    return GallerySection(
      title: 'HOD',
      items: [
        GalleryItem(
          label: 'H1. Assign paper setter',
          children: [
            SetterAssignmentForm(
              exams: [_exam(0, 'Mid Term'), _exam(1, 'Final Term')],
              onTeacherChanged: (int exam, int? teacher) {
                setState(() {
                  _teachers[exam] = teacher;
                });
              },
              onClosChanged: (int exam, Set<int> chosen) {
                setState(() {
                  _clos[exam] = chosen;
                });
              },
              onSave: () {
                saySample(context, 'save assignment');
              },
            ),
          ],
        ),
        GalleryItem(
          label: 'H2. Assignment locked, with an error',
          children: [
            SetterAssignmentForm(
              exams: const [
                ExamAssignment(
                  examLabel: 'Mid Term',
                  teachers: sampleTeachers,
                  teacherId: 1,
                  clos: sampleClos,
                  cloIds: {1, 2},
                  teacherLocked: true,
                  closLocked: true,
                ),
              ],
              errorMessage: 'Sample error: the assignment was not saved.',
              onTeacherChanged: (int exam, int? teacher) {},
              onClosChanged: (int exam, Set<int> chosen) {},
              onSave: null,
            ),
          ],
        ),
        GalleryItem(
          label: 'H3. CLO rules (Request Changes has no API yet)',
          children: [
            CloRuleList(
              clos: sampleClos,
              onRequestChanges: null,
              onApprove: () {
                saySample(context, 'approve CLO rule');
              },
            ),
            const CloRuleList(
              clos: [],
              showActions: false,
              onRequestChanges: null,
              onApprove: null,
            ),
          ],
        ),
      ],
    );
  }
}

// Gallery part for the Director and Acting Director widgets.
class DirectorGallery extends StatefulWidget {
  const DirectorGallery({super.key});

  @override
  State<DirectorGallery> createState() {
    return _DirectorGalleryState();
  }
}

class _DirectorGalleryState extends State<DirectorGallery> {
  final TextEditingController _edit = TextEditingController();
  final TextEditingController _comment = TextEditingController();
  ReviewCardMode _mode = ReviewCardMode.viewing;
  bool _teachersShown = false;

  @override
  void dispose() {
    _edit.dispose();
    _comment.dispose();
    super.dispose();
  }

  void _setMode(ReviewCardMode mode) {
    setState(() {
      _mode = mode;
      if (mode == ReviewCardMode.editing) {
        _edit.text = sampleQuestion.text;
      }
    });
  }

  void _openReview() {
    showAppSheet<void>(
      context,
      BottomSheetFrame(
        title: 'Review Paper',
        subtitle: 'CS-301 • Final Term',
        footer: ReviewActionBar(
          onRequestChanges: () {},
          // Disabled until every question has been viewed.
          onApprove: null,
        ),
        children: [
          FilledToggle(
            labels: const ['Full Paper', 'Extra Questions'],
            selectedIndex: 0,
            onSelected: (int value) {},
          ),
          const ReviewQuestionCard(
            numberLabel: 'Q1',
            content: sampleQuestion,
            createdBy: sampleTeacher,
          ),
          const ReviewQuestionCard(
            numberLabel: 'Q2',
            content: sampleQuestion,
            createdBy: 'Bilal Ahmed',
          ),
        ],
      ),
    );
  }

  void _openHandoverForm() {
    showAppSheet<bool>(
      context,
      HandoverFormSheet(
        replacements: sampleTeachers,
        today: DateTime.now(),
        onConfirm: (int id, DateTime start, DateTime end, String reason) {
          return fakeSuccess();
        },
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    return GallerySection(
      title: 'Director and Acting Director',
      items: [
        GalleryItem(
          label: 'R1. Review question (tap the comment or edit icon)',
          children: [
            ReviewQuestionCard(
              numberLabel: 'Q1',
              content: sampleQuestion,
              createdBy: sampleTeacher,
              mode: _mode,
              onMoveDown: () {
                saySample(context, 'move question down');
              },
              onComment: () {
                _setMode(ReviewCardMode.commenting);
              },
              onEdit: () {
                _setMode(ReviewCardMode.editing);
              },
              onDelete: () {
                saySample(context, 'delete question');
              },
              editController: _edit,
              onCancelEdit: () {
                _setMode(ReviewCardMode.viewing);
              },
              onSaveEdit: () {
                _setMode(ReviewCardMode.viewing);
              },
              commentController: _comment,
              onSendComment: () {
                _comment.clear();
                _setMode(ReviewCardMode.viewing);
              },
            ),
          ],
        ),
        GalleryItem(
          label: 'R2. Review buttons and full review sheet',
          children: [
            ReviewActionBar(onRequestChanges: () {}, onApprove: () {}),
            AppButton(
              label: 'Open review sheet',
              variant: AppButtonVariant.outline,
              size: AppButtonSize.medium,
              expand: true,
              onPressed: _openReview,
            ),
          ],
        ),
        GalleryItem(
          label: 'R3. Courses (tap Show)',
          children: [
            CourseTeachersCard(
              code: 'OOP',
              title: 'Object Oriented Programming',
              teacherCount: 2,
              teachers: const [sampleTeacher, 'Bilal Ahmed'],
              expanded: _teachersShown,
              onToggle: () {
                setState(() {
                  _teachersShown = !_teachersShown;
                });
              },
            ),
          ],
        ),
        GalleryItem(
          label: 'R4. Role handover: none, active and history',
          children: [
            NoHandoverCard(onStart: _openHandoverForm),
            ActiveHandoverCard(
              replacementName: sampleTeacher,
              untilLabel: 'Until 15 Jan 2027',
              onEnd: () {
                saySample(context, 'end handover');
              },
            ),
            const HandoverHistoryRow(
              name: 'Bilal Ahmed',
              periodLabel: '1 Sep 2026 - 9 Sep 2026',
            ),
            const EmptyState(
              title: 'No previous handovers',
              message: 'Finished handovers appear here.',
              icon: Icons.history,
            ),
          ],
        ),
      ],
    );
  }
}
