import 'dart:typed_data';

import 'package:material_ui/material_ui.dart';

import '../../widgets/shared/app_avatar.dart';
import '../../widgets/shared/app_banner.dart';
import '../../widgets/shared/app_button.dart';
import '../../widgets/shared/app_dropdown.dart';
import '../../widgets/shared/app_snack_bar.dart';
import '../../widgets/shared/app_text_field.dart';
import '../../widgets/shared/archived_question_card.dart';
import '../../widgets/shared/bottom_sheet_frame.dart';
import '../../widgets/shared/card_action_row.dart';
import '../../widgets/shared/circle_icon_button.dart';
import '../../widgets/shared/clo_multi_select.dart';
import '../../widgets/shared/comment_widgets.dart';
import '../../widgets/shared/confirm_dialog.dart';
import '../../widgets/shared/course_card.dart';
import '../../widgets/shared/date_field.dart';
import '../../widgets/shared/editor_toolbar.dart';
import '../../widgets/shared/filter_chips.dart';
import '../../widgets/shared/gallery_layout.dart';
import '../../widgets/shared/headers.dart';
import '../../widgets/shared/notification_tile.dart';
import '../../widgets/shared/overflow_menu.dart';
import '../../widgets/shared/paper_preview_view.dart';
import '../../widgets/shared/person_row.dart';
import '../../widgets/shared/profile_widgets.dart';
import '../../widgets/shared/result_dialog.dart';
import '../../widgets/shared/role_bottom_nav.dart';
import '../../widgets/shared/section_card.dart';
import '../../widgets/shared/segment_tabs.dart';
import '../../widgets/shared/session_hero_card.dart';
import '../../widgets/shared/state_views.dart';
import '../../widgets/shared/status_badge.dart';
import 'gallery_sample_data.dart';

// Gallery part for the widgets that more than one role uses.
class SharedGallery extends StatefulWidget {
  const SharedGallery({super.key});

  @override
  State<SharedGallery> createState() {
    return _SharedGalleryState();
  }
}

class _SharedGalleryState extends State<SharedGallery> {
  // Sample choices that the examples keep.
  final TextEditingController _comment = TextEditingController();
  int _navIndex = 0;
  int _filter = 0;
  int _tab = 0;
  int _toggle = 0;
  int _expandedCard = 0;
  int? _teacher;
  String? _session;
  DateTime? _date;
  final Set<int> _clos = <int>{1};

  @override
  void dispose() {
    _comment.dispose();
    super.dispose();
  }

  void _say(String action) {
    saySample(context, action);
  }

  // ---------- Windows opened by the buttons ----------
  Future<void> _openMenu() async {
    final String? chosen = await showOverflowMenu(context, const [
      MenuOption(
        value: 'Profile',
        label: 'Profile',
        icon: Icons.person_outline,
      ),
      MenuOption(value: 'Wishlist', label: 'Wishlist', icon: Icons.star_border),
      MenuOption(value: 'Trash', label: 'Trash', icon: Icons.delete_outline),
      MenuOption(value: 'Log out', label: 'Log out', icon: Icons.logout),
    ]);
    if (chosen != null && mounted) {
      _say(chosen);
    }
  }

  Future<void> _openConfirm(ConfirmDialog dialog) async {
    final bool done = await showConfirmDialog(context, dialog);
    if (done && mounted) {
      showAppSnackBar(context, 'Done (sample)');
    }
  }

  void _approve() {
    _openConfirm(
      ConfirmDialog(
        title: 'Approve paper?',
        message: 'The approved paper becomes available to the Data Cell.',
        confirmLabel: 'Approve',
        onConfirm: (String comment) {
          return fakeSuccess();
        },
      ),
    );
  }

  void _requestChanges() {
    _openConfirm(
      ConfirmDialog(
        title: 'Request changes?',
        message: 'The paper goes back to the teacher.',
        confirmLabel: 'Request Changes',
        destructive: true,
        commentLabel: 'Comment',
        commentHint: 'What should the teacher change?',
        helper: 'This example fails on purpose to show the error message.',
        onConfirm: (String comment) {
          return fakeFailure();
        },
      ),
    );
  }

  void _signOut() {
    _openConfirm(
      ConfirmDialog(
        title: 'Sign out?',
        message: 'You will need to sign in again.',
        confirmLabel: 'Sign out',
        destructive: true,
        onConfirm: (String comment) {
          return fakeSuccess();
        },
      ),
    );
  }

  void _openResult() {
    showDialog<void>(
      context: context,
      builder: (BuildContext dialogContext) {
        return ResultDialog(
          title: 'Paper Submitted!',
          message: 'The Director has been notified.',
          summaryTitle: 'Summary',
          rows: const [
            SummaryRow('Course', 'CS-301'),
            SummaryRow('Total marks', '60'),
            SummaryRow(
              'Status',
              'Waiting for review',
              badgeTone: StatusTone.info,
            ),
          ],
          footnote: 'You can follow the status on your home screen.',
          primaryLabel: 'Back to Home',
          onPrimary: () {
            Navigator.pop(dialogContext);
          },
          secondaryLabel: 'Preview Paper',
          onSecondary: () {
            Navigator.pop(dialogContext);
          },
        );
      },
    );
  }

  void _openComments() {
    showAppSheet<void>(
      context,
      BottomSheetFrame(
        title: 'Comments',
        subtitle: 'CS-301 • Question 2',
        footer: CommentComposer(
          controller: _comment,
          onSend: () {
            _comment.clear();
          },
        ),
        children: [
          CommentTile(
            author: 'Dr. Sample Director',
            roleAndTime: 'Director • 1d ago',
            text: 'Please make the second part clearer.',
            onReply: () {},
            onAcknowledge: () {},
          ),
          const CommentTile(
            author: sampleTeacher,
            roleAndTime: 'Teacher • 2h ago',
            text: 'I have rewritten it.',
          ),
          const InfoNote(
            text: 'Comments are visible to the submitting teacher.',
          ),
        ],
      ),
    );
  }

  void _openArchive() {
    showAppSheet<void>(
      context,
      BottomSheetFrame(
        title: 'Spring 2026 Final',
        subtitle: 'CS-301 • Read only',
        titleBadge: const StatusBadge(
          label: 'Approved',
          tone: StatusTone.success,
        ),
        children: [
          ArchivedQuestionCard(
            numberLabel: 'Question 1',
            marksLabel: '10 marks',
            text: 'Explain encapsulation with an example.',
            onCopy: () {},
          ),
          const ArchivedQuestionCard(
            numberLabel: 'Question 2',
            marksLabel: '15 marks',
            text: 'Design classes for a library system.',
          ),
        ],
      ),
    );
  }

  // state is "pdf", "loading" or "error".
  void _openPreview(String state) {
    Uint8List? bytes;
    if (state == 'pdf') {
      bytes = samplePdf();
    }
    Navigator.push(
      context,
      MaterialPageRoute<void>(
        builder: (BuildContext pageContext) {
          String? problem;
          if (state == 'error') {
            problem = 'The paper could not be loaded.';
          }
          return Scaffold(
            body: SafeArea(
              child: PaperPreviewView(
                bytes: bytes,
                fileName: 'sample-paper.pdf',
                errorMessage: problem,
                onBack: () {
                  Navigator.pop(pageContext);
                },
                onRetry: () {},
                onDownload: () {},
              ),
            ),
          );
        },
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    return GallerySection(
      title: 'Shared widgets',
      items: [
        ..._headerItems(),
        ..._buttonItems(),
        ..._inputItems(),
        ..._cardItems(),
        ..._profileItems(),
        ..._feedbackItems(),
        ..._windowItems(),
      ],
    );
  }

  List<Widget> _headerItems() {
    return [
      GalleryItem(
        label: 'S1. Home headers (normal, and Acting Director with Exit)',
        children: [
          UserHeader(
            name: sampleTeacher,
            role: 'Assistant Professor',
            hasUnread: true,
            onNotifications: () {
              _say('open notifications');
            },
            onMore: _openMenu,
          ),
          UserHeader(
            name: sampleLongName,
            role: 'Acting Director',
            onNotifications: () {},
            onMore: _openMenu,
            onExit: () {
              _say('leave Director view');
            },
          ),
        ],
      ),
      GalleryItem(
        label: 'S2. Screen headers (back button, logo, green title)',
        children: [
          ScreenHeader(
            title: 'Notifications',
            onBack: () {},
            actions: [
              CircleIconButton(
                icon: Icons.info_outline,
                tooltip: 'Information',
                onPressed: () {},
              ),
            ],
          ),
          const ScreenHeader(title: 'Archived Papers', showLogo: true),
          ScreenHeader(
            title: 'Import Academic Data',
            subtitle: 'Fall 2026',
            highlight: true,
            onBack: () {},
          ),
        ],
      ),
      GalleryItem(
        label: 'S3. Current session card (all variants)',
        children: [
          SessionHeroCard(
            sessionLabel: 'Fall 2026',
            receivedCount: 3,
            totalCount: 12,
            onOpenDirector: () {
              _say('open Director dashboard');
            },
          ),
          const SessionHeroCard(sessionLabel: 'Fall 2026'),
          const SessionHeroCard(sessionLabel: null),
        ],
      ),
      GalleryItem(
        label: 'S4. Bottom navigation (Data Cell, Teacher, Director, HOD)',
        children: [
          _nav(RoleTabs.dataCell),
          _nav(RoleTabs.teacher),
          _nav(RoleTabs.director),
          _nav(RoleTabs.hod),
        ],
      ),
    ];
  }

  Widget _nav(List<NavTab> tabs) {
    int index = _navIndex;
    if (index >= tabs.length) {
      index = 0;
    }
    return RoleBottomNav(
      tabs: tabs,
      currentIndex: index,
      onSelected: (int value) {
        setState(() {
          _navIndex = value;
        });
      },
    );
  }

  List<Widget> _buttonItems() {
    return [
      GalleryItem(
        label: 'S5. Buttons: colors',
        children: [
          AppButton(label: 'Confirm Import', expand: true, onPressed: () {}),
          AppButton(
            label: 'Request Changes',
            variant: AppButtonVariant.danger,
            expand: true,
            onPressed: () {},
          ),
          AppButton(
            label: 'Sign Out from Portal',
            variant: AppButtonVariant.dangerSoft,
            expand: true,
            onPressed: () {},
          ),
          AppButton(
            label: 'Cancel',
            variant: AppButtonVariant.outline,
            expand: true,
            onPressed: () {},
          ),
          AppButton(
            label: 'Close',
            variant: AppButtonVariant.light,
            expand: true,
            onPressed: () {},
          ),
        ],
      ),
      GalleryItem(
        label: 'S6. Buttons: sizes, disabled, busy and text link',
        children: [
          AppButton(
            label: 'Sign in',
            size: AppButtonSize.login,
            expand: true,
            onPressed: () {},
          ),
          AppButton(
            label: 'Medium with icon',
            size: AppButtonSize.medium,
            icon: Icons.add,
            onPressed: () {},
          ),
          AppButton(
            label: 'Small pill',
            size: AppButtonSize.small,
            pill: true,
            onPressed: () {},
          ),
          const AppButton(label: 'Disabled', expand: true, onPressed: null),
          AppButton(
            label: 'Saving',
            busy: true,
            expand: true,
            onPressed: () {},
          ),
          TextLinkButton(
            label: 'Re-upload File',
            icon: Icons.refresh,
            onPressed: () {},
          ),
        ],
      ),
    ];
  }

  List<Widget> _inputItems() {
    return [
      const GalleryItem(
        label: 'S7. Large inputs (login and profile), with error and disabled',
        children: [
          AppTextField(
            label: 'Email',
            hint: 'Enter your email',
            fieldStyle: AppFieldStyle.large,
            prefixIcon: Icons.mail_outline,
          ),
          AppTextField(
            label: 'Password',
            hint: 'Enter your password',
            fieldStyle: AppFieldStyle.large,
            prefixIcon: Icons.lock_outline,
            isPassword: true,
            errorText: 'Enter your password.',
          ),
          AppTextField(
            label: 'Department',
            hint: 'Computer Science',
            fieldStyle: AppFieldStyle.large,
            enabled: false,
          ),
        ],
      ),
      const GalleryItem(
        label: 'S8. Compact input, text area and search',
        children: [
          AppTextField(label: 'Set Marks', hint: '10'),
          AppTextField(label: 'Comment', hint: 'Write here', lines: 3),
          AppSearchField(hint: 'Search courses'),
        ],
      ),
      GalleryItem(
        label: 'S9. Dropdowns and date picker',
        children: [
          AppDropdown<int>(
            label: 'Teacher',
            options: sampleTeachers,
            value: _teacher,
            onChanged: (int? value) {
              setState(() {
                _teacher = value;
              });
            },
          ),
          AppDropdown<int>(
            label: 'No options',
            options: const [],
            value: null,
            onChanged: (int? value) {},
          ),
          DateField(
            label: 'New deadline',
            value: _date,
            firstDate: DateTime(2026),
            lastDate: DateTime(2028),
            onChanged: (DateTime value) {
              setState(() {
                _date = value;
              });
            },
          ),
        ],
      ),
      GalleryItem(
        label: 'S10. Filter chips and filter dropdown',
        children: [
          FilterChipBar(
            options: const [
              FilterOption('All', count: 8),
              FilterOption('Pending', count: 3),
              FilterOption('Approved', count: 4),
              FilterOption('Changes Required', count: 1),
            ],
            selectedIndex: _filter,
            onSelected: (int value) {
              setState(() {
                _filter = value;
              });
            },
          ),
          Row(
            children: [
              FilterDropdownChip(
                label: 'Session',
                values: const ['Fall 2026', 'Spring 2026'],
                selected: _session,
                onChanged: (String? value) {
                  setState(() {
                    _session = value;
                  });
                },
              ),
            ],
          ),
        ],
      ),
      GalleryItem(
        label: 'S11. Tabs and two-button toggle',
        children: [
          UnderlineTabs(
            labels: const ['Users', 'Courses', 'Allocations', 'Sections'],
            selectedIndex: _tab,
            onSelected: (int value) {
              setState(() {
                _tab = value;
              });
            },
          ),
          FilledToggle(
            labels: const ['Full Paper', 'Extra Questions'],
            selectedIndex: _toggle,
            onSelected: (int value) {
              setState(() {
                _toggle = value;
              });
            },
          ),
        ],
      ),
      GalleryItem(
        label: 'S12. Question toolbar and CLO checkboxes',
        children: [
          EditorToolbar(
            onTool: (EditorTool tool) {
              _say(tool.name);
            },
          ),
          CloMultiSelect(
            options: sampleClos,
            selected: _clos,
            onToggle: (int id) {
              setState(() {
                if (_clos.contains(id)) {
                  _clos.remove(id);
                } else {
                  _clos.add(id);
                }
              });
            },
          ),
        ],
      ),
    ];
  }

  List<Widget> _cardItems() {
    return [
      const GalleryItem(
        label: 'S13. Status pills (small and large)',
        children: [
          Row(
            mainAxisAlignment: MainAxisAlignment.spaceBetween,
            children: [
              StatusBadge(label: 'Approved', tone: StatusTone.success),
              StatusBadge(label: 'Pending', tone: StatusTone.warning),
              StatusBadge(label: 'In review', tone: StatusTone.info),
            ],
          ),
          Row(
            mainAxisAlignment: MainAxisAlignment.spaceBetween,
            children: [
              StatusBadge(label: 'Rejected', tone: StatusTone.error),
              StatusBadge(label: 'Completed', tone: StatusTone.neutral),
            ],
          ),
          Row(
            children: [
              StatusBadge(label: 'Easy', tone: StatusTone.success, large: true),
            ],
          ),
        ],
      ),
      GalleryItem(
        label:
            'S14. Course cards (tap to expand): Teacher, Director, Data Cell',
        children: [
          _course(0, 'Changes Required', StatusTone.warning, [
            CardAction('CLO', () {}),
            CardAction('Topics', () {}),
            CardAction('Workspace', () {}, icon: Icons.arrow_forward),
          ], true),
          _course(1, 'Waiting for review', StatusTone.info, [
            CardAction('Review', () {}),
          ], true),
          _course(2, 'Approved', StatusTone.success, [
            CardAction('Submit', () {}),
          ], false),
        ],
      ),
      const GalleryItem(
        label: 'S15. White section card and read-only question body',
        children: [SectionCard(child: sampleQuestion)],
      ),
      GalleryItem(
        label: 'S16. Person rows',
        children: [
          PersonRow(
            name: sampleTeacher,
            badgeLabel: 'Pending',
            badgeTone: StatusTone.warning,
            actionLabel: 'Send Reminder',
            onAction: () {},
          ),
          const PersonRow(
            name: 'Bilal Ahmed',
            badgeLabel: 'Submitted',
            badgeTone: StatusTone.success,
          ),
          const Row(
            children: [
              AppAvatar(name: sampleTeacher),
              AppAvatar(name: 'Bilal Ahmed'),
            ],
          ),
        ],
      ),
    ];
  }

  Widget _course(
    int index,
    String status,
    StatusTone tone,
    List<CardAction> actions,
    bool info,
  ) {
    VoidCallback? onInfo;
    if (info) {
      onInfo = () {
        _say('course details (see T14)');
      };
    }
    return CourseCard(
      code: 'CS-30${index + 1}',
      title: 'Object Oriented Programming',
      badgeLabel: status,
      badgeTone: tone,
      detailLabel: 'Submitted by',
      detail: sampleTeacher,
      expanded: _expandedCard == index,
      onTap: () {
        setState(() {
          if (_expandedCard == index) {
            _expandedCard = -1;
          } else {
            _expandedCard = index;
          }
        });
      },
      actions: CardActionRow(onInfo: onInfo, actions: actions),
    );
  }

  List<Widget> _profileItems() {
    return [
      GalleryItem(
        label: 'S17. Profile card, photo and menu rows',
        children: [
          ProfileCard(
            name: sampleTeacher,
            designation: 'Assistant Professor',
            department: 'Department of Computer Science',
            onEdit: () {},
          ),
          EditablePhoto(name: sampleTeacher, onPressed: () {}),
          EditablePhoto(name: sampleTeacher, canRemove: true, onPressed: () {}),
          MenuTile(
            icon: Icons.notifications_none,
            label: 'Notifications',
            onTap: () {},
          ),
          MenuTile(
            icon: Icons.settings_outlined,
            label: 'Session Settings',
            onTap: () {},
          ),
        ],
      ),
      GalleryItem(
        label: 'S18. Notifications',
        children: [
          const NotificationGroupHeading(label: 'Today'),
          NotificationTile(
            title: 'Paper approved',
            message: 'Your CS-301 final paper was approved.',
            timeLabel: '2h ago',
            unread: true,
            onTap: () {},
          ),
          NotificationTile(
            title: 'Reminder',
            message: 'Topic coverage is due tomorrow.',
            timeLabel: '1d ago',
            unread: false,
            onTap: () {},
          ),
        ],
      ),
    ];
  }

  List<Widget> _feedbackItems() {
    return [
      const GalleryItem(
        label: 'S19. Message banners',
        children: [
          AppBanner(message: 'Successfully imported', tone: BannerTone.success),
          AppBanner(
            message: 'Waiting for 1 teacher.',
            tone: BannerTone.caution,
          ),
          AppBanner(message: 'The file was rejected.', tone: BannerTone.error),
          AppBanner(message: 'A new version exists.', tone: BannerTone.info),
        ],
      ),
      GalleryItem(
        label: 'S20. Loading, empty, error, offline and permission states',
        children: [
          const LoadingView(),
          const EmptyState(
            title: 'No papers yet',
            message: 'Papers appear here once they are assigned.',
          ),
          ErrorState(message: 'The list could not be loaded.', onRetry: () {}),
          ErrorState(
            message: 'Check that the API is running.',
            offline: true,
            onRetry: () {},
          ),
          PermissionState(onAction: () {}),
          PermissionState(sessionExpired: true, onAction: () {}),
        ],
      ),
    ];
  }

  List<Widget> _windowItems() {
    return [
      GalleryItem(
        label: 'S21. Open: menu and bottom messages',
        children: [
          _open('Open "..." menu', _openMenu),
          _open('Show message', () {
            showAppSnackBar(context, 'Saved');
          }),
          _open('Show error message', () {
            showAppSnackBar(context, 'Could not save', isError: true);
          }),
          _open('Show message with Undo', () {
            showAppSnackBar(
              context,
              'Moved to Paper',
              onUndo: () {
                showAppSnackBar(context, 'Undone (sample)');
              },
            );
          }),
        ],
      ),
      GalleryItem(
        label: 'S22. Open: dialogs',
        children: [
          _open('Approve dialog', _approve),
          _open('Request changes dialog (comment + error)', _requestChanges),
          _open('Sign out dialog', _signOut),
          _open('Success dialog', _openResult),
        ],
      ),
      GalleryItem(
        label: 'S23. Open: shared sheets and PDF preview',
        children: [
          _open('Comments sheet', _openComments),
          _open('Archived paper sheet', _openArchive),
          _open('PDF preview', () {
            _openPreview('pdf');
          }),
          _open('PDF preview: loading', () {
            _openPreview('loading');
          }),
          _open('PDF preview: failed', () {
            _openPreview('error');
          }),
        ],
      ),
    ];
  }

  // A button that opens one example window.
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
