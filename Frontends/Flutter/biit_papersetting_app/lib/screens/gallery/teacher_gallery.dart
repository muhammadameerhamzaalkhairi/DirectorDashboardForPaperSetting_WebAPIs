import 'package:material_ui/material_ui.dart';

import '../../widgets/shared/app_button.dart';
import '../../widgets/shared/app_dropdown.dart';
import '../../widgets/shared/app_snack_bar.dart';
import '../../widgets/shared/bottom_sheet_frame.dart';
import '../../widgets/shared/confirm_dialog.dart';
import '../../widgets/shared/gallery_layout.dart';
import '../../widgets/shared/state_views.dart';
import '../../widgets/shared/status_badge.dart';
import '../../widgets/teacher/clo_manager_sheet.dart';
import '../../widgets/teacher/course_details_sheet.dart';
import '../../widgets/teacher/coverage_sheet.dart';
import '../../widgets/teacher/difficulty_selector.dart';
import '../../widgets/teacher/paper_info_card.dart';
import '../../widgets/teacher/question_card.dart';
import '../../widgets/teacher/question_chip_strip.dart';
import '../../widgets/teacher/question_editor_widgets.dart';
import '../../widgets/teacher/remove_question_sheet.dart';
import '../../widgets/teacher/similarity_sheet.dart';
import '../../widgets/teacher/submission_checklist_sheet.dart';
import '../../widgets/teacher/total_marks_bar.dart';
import '../../widgets/teacher/trash_card.dart';
import '../../widgets/teacher/wish_widgets.dart';
import '../../widgets/shared/clo_multi_select.dart';
import '../../widgets/shared/editor_toolbar.dart';
import 'gallery_sample_data.dart';

// Gallery part for the Teacher widgets.
class TeacherGallery extends StatefulWidget {
  const TeacherGallery({super.key});

  @override
  State<TeacherGallery> createState() {
    return _TeacherGalleryState();
  }
}

class _TeacherGalleryState extends State<TeacherGallery> {
  final TextEditingController _totalMarks = TextEditingController(text: '60');
  final TextEditingController _marks = TextEditingController(text: '10');
  final TextEditingController _question = TextEditingController();
  final TextEditingController _partText = TextEditingController();
  final TextEditingController _partMarks = TextEditingController(text: '4');
  final List<String> _chips = ['Q1 • 10', 'Q2 • 15', 'Q3 • 5', 'Q4 • 10'];
  int _selectedChip = 0;
  int? _topic = 1;
  int? _assignee;
  Set<int> _clos = <int>{1};
  String _difficulty = 'Medium';

  @override
  void dispose() {
    _totalMarks.dispose();
    _marks.dispose();
    _question.dispose();
    _partText.dispose();
    _partMarks.dispose();
    super.dispose();
  }

  void _say(String action) {
    saySample(context, action);
  }

  void _moveChip(int from, int to) {
    setState(() {
      final String moved = _chips.removeAt(from);
      _chips.insert(to, moved);
      _selectedChip = to;
    });
  }

  // ---------- Sheets and dialogs ----------
  Future<void> _openRemove() async {
    final RemoveChoice? choice = await showAppSheet<RemoveChoice>(
      context,
      const RemoveQuestionSheet(numberLabel: 'Q2'),
    );
    if (!mounted || choice == null) {
      return;
    }
    String message = 'Question deleted';
    if (choice == RemoveChoice.moveToExtras) {
      message = 'Moved to Extras';
    }
    showAppSnackBar(
      context,
      message,
      onUndo: () {
        showAppSnackBar(context, 'Undone (sample)');
      },
    );
  }

  void _openDeleteExtra() {
    showConfirmDialog(
      context,
      ConfirmDialog(
        title: 'Delete this extra question?',
        message: 'It is removed from the extra questions.',
        confirmLabel: 'Delete',
        destructive: true,
        onConfirm: (String comment) {
          return fakeSuccess();
        },
      ),
    );
  }

  void _openCoverage(bool locked) {
    showAppSheet<bool>(
      context,
      CoverageSheet(
        locked: locked,
        weeks: const [
          CoverageWeek('Week 1', [
            CoverageTopic(
              1,
              'Classes and objects',
              subtopics: ['Constructors', 'Access modifiers'],
            ),
            CoverageTopic(2, 'Encapsulation'),
          ]),
          CoverageWeek('Week 2', [
            CoverageTopic(3, 'Inheritance'),
            CoverageTopic(4, 'Polymorphism', subtopics: ['Overriding']),
          ]),
        ],
        initiallyCovered: const {1, 2},
        sections: const [
          DropdownOption<int>(1, 'BSCS-4A'),
          DropdownOption<int>(2, 'BSCS-4B'),
        ],
        sectionId: 1,
        onSectionChanged: (int? section) {},
        onSubmit: (Set<int> topics, bool allSections) {
          return fakeSuccess();
        },
      ),
    );
  }

  void _openCloManager() {
    showAppSheet<bool>(
      context,
      CloManagerSheet(
        clos: sampleClos,
        onSave: (List<CloOption> clos, Set<int> proposed) {
          return fakeSuccess();
        },
      ),
    );
  }

  void _openDetails() {
    showAppSheet<void>(
      context,
      CourseDetailsSheet(
        courseCode: 'CS-301',
        courseTitle: 'Object Oriented Programming',
        dueLabel: 'Due 5 Jan 2027',
        examLine: 'Final Exam • Fall 2026',
        statusLabel: 'Draft',
        statusTone: StatusTone.info,
        teachers: [
          const CourseTeacher(sampleTeacher, submitted: true),
          CourseTeacher('Bilal Ahmed', submitted: false, onRemind: () {}),
        ],
        commonTopics: const ['Classes and objects', 'Encapsulation'],
        topicDetails: const [
          TopicCoverage('Classes and objects', [true, true]),
          TopicCoverage('Polymorphism', [true, false]),
        ],
      ),
    );
  }

  // state is "matches", "none" or "calculating".
  void _openSimilarity(String state) {
    List<SimilarityMatch> matches = const [];
    if (state == 'matches') {
      matches = const [
        SimilarityMatch(
          paperLabel: 'Spring 2026 · Final Exam',
          percent: 40,
          questions: 'Current questions: Q2, Q4',
        ),
        SimilarityMatch(
          paperLabel: 'Fall 2025 · Final Exam',
          percent: 20,
          questions: 'Current questions: Q1',
        ),
      ];
    }
    showAppSheet<void>(
      context,
      SimilaritySheet(
        teachersLine: '3 teachers',
        matches: matches,
        calculating: state == 'calculating',
      ),
    );
  }

  // state is "passed", "failed" or "stale".
  void _openChecklist(String state) {
    final bool cloPassed = state != 'failed';
    String? cloDetail;
    if (!cloPassed) {
      cloDetail = 'Q3 has no CLO.';
    }
    showAppSheet<void>(
      context,
      SubmissionChecklistSheet(
        stale: state == 'stale',
        items: [
          const ChecklistItem('Question marks match the total', passed: true),
          ChecklistItem(
            'Every question has a CLO',
            passed: cloPassed,
            detail: cloDetail,
          ),
        ],
        onSubmit: () {
          Navigator.pop(context);
        },
        onRecheck: () {
          Navigator.pop(context);
        },
      ),
    );
  }

  Future<void> _openAddWish() async {
    final String? wish = await showDialog<String>(
      context: context,
      builder: (BuildContext dialogContext) {
        return const AddWishDialog();
      },
    );
    if (wish != null && mounted) {
      showAppSnackBar(context, 'Added: $wish');
    }
  }

  @override
  Widget build(BuildContext context) {
    return GallerySection(
      title: 'Teacher',
      items: [
        ..._workspaceItems(),
        ..._editorItems(),
        ..._listItems(),
        ..._windowItems(),
      ],
    );
  }

  List<Widget> _workspaceItems() {
    VoidCallback? previous;
    if (_selectedChip > 0) {
      previous = () {
        setState(() {
          _selectedChip = _selectedChip - 1;
        });
      };
    }
    VoidCallback? next;
    if (_selectedChip < _chips.length - 1) {
      next = () {
        setState(() {
          _selectedChip = _selectedChip + 1;
        });
      };
    }
    return [
      GalleryItem(
        label: 'T1. Paper header card',
        children: [
          PaperInfoCard(
            courseCode: 'CS-301',
            statusLabel: 'Draft',
            statusTone: StatusTone.info,
            title: 'Object Oriented Programming',
            examLine: 'Final Exam • Fall 2026 • 60 Marks',
            preparedBy: sampleTeacher,
            deadline: '5 Jan 2027',
            collaborators: 'Bilal Ahmed',
            onAddQuestion: () {
              _say('add question');
            },
          ),
        ],
      ),
      GalleryItem(
        label: 'T2. Total marks and tools (undo and redo have no API yet)',
        children: [
          TotalMarksBar(
            controller: _totalMarks,
            onSet: () {
              _say('set total marks');
            },
            onPaste: () {
              _say('paste question');
            },
            onCopy: () {
              _say('copy question');
            },
          ),
        ],
      ),
      GalleryItem(
        label: 'T3. Question strip (drag a grip sideways) and pager',
        children: [
          QuestionChipStrip(
            labels: _chips,
            selectedIndex: _selectedChip,
            onSelected: (int index) {
              setState(() {
                _selectedChip = index;
              });
            },
            onMove: _moveChip,
            onAdd: () {
              _say('add question');
            },
          ),
          QuestionPager(
            label: 'Question ${_selectedChip + 1} of ${_chips.length}',
            onPrevious: previous,
            onNext: next,
          ),
        ],
      ),
      GalleryItem(
        label: 'T4. Written question and extra question',
        children: [
          QuestionCard(
            numberLabel: 'Q1',
            content: sampleQuestion,
            author: sampleTeacher,
            directorCommented: true,
            onComments: () {
              _say('open comments (see S23)');
            },
            onCopy: () {
              _say('copy');
            },
            onEdit: () {
              _say('edit');
            },
            onDelete: _openRemove,
          ),
          QuestionCard(
            numberLabel: 'Extra 1',
            content: sampleQuestion,
            author: 'Bilal Ahmed',
            onDelete: _openDeleteExtra,
            onMoveToPaper: () {
              showAppSnackBar(context, 'Moved to Paper', onUndo: () {});
            },
          ),
        ],
      ),
      GalleryItem(
        label: 'T5. New question and assigned question (assigning has no API)',
        children: [
          NewQuestionCard(
            numberLabel: 'Q2',
            teachers: sampleTeachers,
            selectedTeacherId: _assignee,
            onCreate: () {
              _say('create question');
            },
            onTeacherChanged: (int? value) {
              setState(() {
                _assignee = value;
              });
            },
            onAssign: null,
          ),
          AssignedQuestionCard(
            numberLabel: 'Q3',
            teacherName: 'Bilal Ahmed',
            teachers: sampleTeachers,
            onTeacherChanged: (int? value) {
              _say('teacher chosen');
            },
            onChange: () {
              _say('change teacher');
            },
            onDiscard: () {
              _say('remove assignment');
            },
          ),
          AssignedQuestionCard(
            numberLabel: 'Q4',
            teacherName: 'You',
            onWrite: () {
              _say('write question');
            },
          ),
        ],
      ),
    ];
  }

  List<Widget> _editorItems() {
    return [
      GalleryItem(
        label: 'T6. Question fields',
        children: [
          QuestionFields(
            topics: sampleTopics,
            topicId: _topic,
            onTopicChanged: (int? value) {
              setState(() {
                _topic = value;
              });
            },
            clos: sampleClos,
            selectedCloIds: _clos,
            onClosChanged: (Set<int> value) {
              setState(() {
                _clos = value;
              });
            },
            difficulty: _difficulty,
            onDifficultyChanged: (String value) {
              setState(() {
                _difficulty = value;
              });
            },
            marksController: _marks,
            totalLabel: '4',
            textController: _question,
            onTool: (EditorTool tool) {
              _say(tool.name);
            },
          ),
          const DifficultySelector(value: 'Hard', onChanged: null),
        ],
      ),
      GalleryItem(
        label: 'T7. Question part',
        children: [
          QuestionPartEditor(
            label: 'Part (a)',
            fields: QuestionFields(
              topics: sampleTopics,
              topicId: _topic,
              clos: sampleClos,
              difficulty: _difficulty,
              marksController: _partMarks,
              textController: _partText,
              onTool: (EditorTool tool) {
                _say(tool.name);
              },
            ),
            onMoveDown: () {
              _say('move part down');
            },
            onDelete: () {
              _say('delete part');
            },
            onAddSubPart: () {
              _say('add sub part');
            },
          ),
          DashedAddButton(
            label: 'Add Part',
            onPressed: () {
              _say('add part');
            },
          ),
          const DashedAddButton(label: 'Add Sub Part', onPressed: null),
        ],
      ),
    ];
  }

  List<Widget> _listItems() {
    return [
      GalleryItem(
        label: 'T8. Wishlist (no API yet), with its add button',
        children: [
          WishCard(
            text: 'Ask one question about abstract classes.',
            dateLabel: '6 Oct 2026',
            onDelete: () {
              _say('delete wish');
            },
          ),
          Align(
            alignment: Alignment.centerRight,
            child: FloatingActionButton(
              heroTag: 'gallery-add-wish',
              tooltip: 'Add a wish',
              onPressed: _openAddWish,
              child: const Icon(Icons.add),
            ),
          ),
        ],
      ),
      GalleryItem(
        label: 'T9. Trash and empty extra questions',
        children: [
          TrashCard(
            title: 'Q4',
            text: 'Define encapsulation and give one example.',
            deletedLabel: 'Deleted 2 hours ago',
            onRestore: () {
              _say('restore question');
            },
          ),
          const EmptyState(
            title: 'No extra questions',
            message:
                'Questions moved to Extras will appear here. They are excluded '
                'from the paper total and Preview.',
          ),
          const EmptyState(
            title: 'No questions yet',
            message: 'Add the first question of this paper.',
            icon: Icons.quiz_outlined,
          ),
        ],
      ),
      GalleryItem(
        label: 'T10. Footer button',
        children: [
          AppButton(
            label: 'Proceed to Decision',
            expand: true,
            onPressed: () {
              _openChecklist('passed');
            },
          ),
        ],
      ),
    ];
  }

  List<Widget> _windowItems() {
    return [
      GalleryItem(
        label: 'T11. Open: remove and delete',
        children: [
          _open('Remove question sheet', _openRemove),
          _open('Delete extra question dialog', _openDeleteExtra),
          _open('Add wish dialog', _openAddWish),
        ],
      ),
      GalleryItem(
        label: 'T12. Open: topics and CLOs',
        children: [
          _open('Topics covered sheet', () {
            _openCoverage(false);
          }),
          _open('Topics covered sheet: locked', () {
            _openCoverage(true);
          }),
          _open('CLO manager sheet', _openCloManager),
        ],
      ),
      GalleryItem(
        label: 'T13. Open: similarity report',
        children: [
          _open('Similarity: matches', () {
            _openSimilarity('matches');
          }),
          _open('Similarity: no matches', () {
            _openSimilarity('none');
          }),
          _open('Similarity: calculating', () {
            _openSimilarity('calculating');
          }),
        ],
      ),
      GalleryItem(
        label: 'T14. Open: course details and submission checklist',
        children: [
          _open('Course details sheet', _openDetails),
          _open('Checklist: all passed', () {
            _openChecklist('passed');
          }),
          _open('Checklist: one failed', () {
            _openChecklist('failed');
          }),
          _open('Checklist: paper changed', () {
            _openChecklist('stale');
          }),
        ],
      ),
    ];
  }

  Widget _open(String label, VoidCallback onPressed) {
    return AppButton(
      label: label,
      variant: AppButtonVariant.outline,
      size: AppButtonSize.medium,
      expand: true,
      onPressed: onPressed,
    );
  }
}
