# Design values and widget inventory

Sources: Figma file `my-project-screens` (read-only) and `Frontends/Mockups.pdf` (26 pages).
Figma decides colors, fonts and component appearance. The PDF decides page order and role flows.

## 1. How the values were measured

- The Figma file has **no variables and no color, text or effect styles**. All values come from the raw layer fills, strokes, text layers and effects of the phone frames.
- Phone frames are **420 px wide**.
- The code is in `lib/theme/`. Counts show how often a value occurs in Figma.

## 2. Colors (`app_colors.dart`)

| Name | Hex | Used for |
| --- | --- | --- |
| primary | `#004741` | primary buttons, headings, selected items (185 fills) |
| primaryPanel | `#145550` | panels on the green hero card |
| background | `#F0EDE4` | page and sheet background |
| surface | `#FFFFFF` | cards, inputs, dialogs, bottom bar |
| surfaceMuted | `#F5F7F3` | read-only "Current session" panel |
| segmentTrack | `#EAE7DC` | difficulty selector track |
| textPrimary / textSecondary | `#1A1A1A` / `#666666` | main and secondary text |
| textMuted / textSlate / textDropdown | `#5F5E5A` / `#5C6B67` / `#6B7280` | card sub-lines, helper text, dropdown text |
| textPlaceholder / textInactive | `#7A7A7A` / `#AAAAAA` | search placeholder, inactive tabs |
| textHint / textSubtitle | black 40% / black 71% | login placeholder and subtitle |
| border / borderChip / borderInput / borderMint | `#E0DBCE` / `#DDDDDD` / `#E0DED6` / `#D7DEDA` | outlines |
| success | `#E8F5E9` + `#2E7D32` | Approved, Submitted, Create a Paper, Valid Row |
| warning | `#FFF3E0` + `#E65100` | Not Submitted, Changes Required, Pending, Medium |
| info | `#E3F2FD` + `#1565C0` | Waiting for review, Questions to add, similarity note |
| error | `#FFEBEE` + `#B71C1C` | Rejected |
| caution | `#FFF9E6` + `#8A6D00` | "Waiting for 1 teacher" banner |
| danger | `#B3332E` | Request Changes, Send comment |
| dangerSoft | `#FADBD8` + `#900C0F` | Sign Out, End Active Handover |
| dangerIcon | `#8B3A3A` | trash icons, "Director commented" |
| approveAccent / changesAccent | `#167347` / `#B33636` | bar on top of the two review dialogs |
| notificationDot | `#DC2626` | bell dot |
| actingAccent | `#F59E0A` | Exit pill and outline for Acting Director |
| scrim / dialogScrim | black 40% / `#12251F` 48% | dimmed backgrounds |

## 3. Typography (`app_typography.dart`)

Font: **Inter** (18pt static files) in weights 300, 400, 500, 600, 700, 800 plus 400 and 700 italic.

| Style | Size / weight | Example |
| --- | --- | --- |
| display | 35 / 800 | WELCOME BACK |
| successTitle | 24 / 800 | Import Successful! |
| dialogTitle | 22 / 700 | Add a wish |
| screenTitle | 20 / 700 | Import Academic Data |
| subtitle | 20 / 300 | Sign in to your dashboard |
| buttonLogin / fieldLarge | 20 / 400, 18 / 400 | Sign in, login inputs |
| sectionTitle, userName | 18 / 700 | Database, signed-in name |
| cardTitle, buttonLarge | 16 / 700 | Confirm Import |
| fieldValue | 16 / 500 | profile values |
| fieldLabel, menuItem | 15 / 600, 15 / 500 | Email, Notifications |
| body, button | 14 / 400, 14 / 600 | Submit |
| bodySmall, buttonSmall | 13 / 400, 13 / 600 | CLO text, Done |
| label, chip, userRole, note | 12 / 700, 600, 400, italic | CS-302, All |
| caption | 11 / 500 | helper text |
| navLabel | 10 / 600 | Home |
| badge | 8 / 700 | status pill |

## 4. Shape, spacing and shadows

- Radii: 4, 6, 8, 10, 12, 16 (cards, large buttons), 20 (accent dialogs), 24 (bottom bar), 25 (search), 28 (sheets, hero), 100 (pills).
- Spacing: 4, 8, 10, 12, 16, 20 (screen margin), 24.
- Heights: login input and button 51, button 48 / 44 / 32, input 40, search 44, chip 36, header button 40, bottom bar 68.
- Shadows: see `app_shadows.dart` (field, card, panel, headerButton, hero, bottomNavigation, dialog).

## 5. Normalizations and differences between Figma and the PDF

| Finding | Decision |
| --- | --- |
| About 100 text segments use SF Pro (profile, session dialog, comments, topics) | Use Inter at the same size and weight |
| Two orange variants for "Changes Required" (`#FFF3E8`/`#A33A00` and `#FFF3E0`/`#E65100`) | Use the common `#FFF3E0`/`#E65100` pair |
| Padding values 1, 2, 3, 5, 6, 11, 14, 18 appear occasionally | Round to the spacing scale |
| Button radius varies between pill and 10 on the same card actions (Acting Director pages) | Use 10; pill only for header "Preview" and chips |
| "Rejected" archived card shows the label "Approved" in red | Show "Rejected" |
| Typos: "Changes Reuired", "Preview Import Data" | Use "Changes Required", "Preview Imported Data" |
| Archived and Courses tab is labelled "Papers" on some frames | Use "Archived" |
| Teacher profile header says "Director Profile" | Use the signed-in role: "Faculty Profile" |
| Older home frames ("Welcome, Mr. Amir Rasheed / Dashboard / Mark Topics") sit under bottom sheets | Use the newer header (avatar, name, role) shown in the PDF |
| Figma-only screens: similarity report sheet, comment acknowledgement ("Tap OK") | Included in the inventory |
| Figma hidden layers: remove-question sheet, delete-extra confirmation, empty extras, reorder mode, "Moved to Paper / Undo" | Included as fallback states |
| 8 px badge text and `#AAAAAA` inactive tabs have low contrast | Kept as in Figma; can be raised if you ask |
| Login frame `55:133`: logo 191 px, 66 px from the top, 24 px side margins | Matched in `LoginScreen` and `LoginForm` |
| The Sign in button also has an inner shadow in Figma | Not drawn: Flutter has no built-in inner shadow |
| Chrome on a desktop shrinks controls by default | The theme uses standard (phone) density |
| No Figma frame for a signed-in page before the role screens exist | Temporary `SessionPanel` page per role until Steps 7 onward |

## 6. Widget inventory (built in Step 3)

Files are in `lib/widgets/<folder>/<file>.dart`. Acting Director reuses the Director widgets. Shared theme helper: `theme/dashed_border.dart`.

### Shared (`shared`)

| Widget | File | Variants and states | Used in |
| --- | --- | --- | --- |
| AppFrame | `app_frame` | phone width on wide browser windows | whole app |
| AppButton, TextLinkButton | `app_button` | green, red, pale red, outline, light; login / large / medium / small; icon; pill; disabled; busy | all roles |
| CircleIconButton | `circle_icon_button` | plain, red dot, outlined | headers, course cards |
| AppAvatar | `app_avatar` | photo or initials | headers, profiles, people, comments |
| ScreenHeader, UserHeader | `headers` | back or logo; subtitle; long name cut off; Exit pill when acting | all roles |
| OverflowMenu | `overflow_menu` | options passed in | homes, workspace |
| RoleBottomNav, RoleTabs | `role_bottom_nav` | 3 or 4 tabs per role | all roles |
| SessionHeroCard | `session_hero_card` | session only; progress; Director entry; no current exam | homes |
| AppTextField, AppSearchField | `app_text_field` | large, compact, multiline, search; error; disabled; password eye | all roles |
| AppDropdown | `app_dropdown` | placeholder, selected, locked, no options | session, assignment, handover, question |
| DateField | `date_field` | empty, chosen, error | handover, deadline |
| FilterChipBar, FilterDropdownChip | `filter_chips` | selected, count, sideways scroll | homes, archive, courses |
| StatusBadge | `status_badge` | five tones; small and large | all roles |
| SectionCard | `section_card` | shadow or outline | all roles |
| CourseCard | `course_card` | collapsed / expanded, sub-line, badge, actions | home lists |
| CardActionRow | `card_action_row` | info button; 1 or more actions | expanded course cards |
| UnderlineTabs, FilledToggle | `segment_tabs` | selected tab | workspace, preview, review, details |
| BottomSheetFrame, showAppSheet | `bottom_sheet_frame` | Close pill or X, subtitle, badge, fixed footer | all sheets |
| ConfirmDialog | `confirm_dialog` | green / red; required comment; busy; error | review, delete, publish, handover |
| ResultDialog, SummaryList | `result_dialog` | summary rows, one or two buttons | import, submission, receipt |
| ProfileCard, EditablePhoto, MenuTile | `profile_widgets` | photo or initials; uploading | profiles |
| NotificationTile, NotificationGroupHeading | `notification_tile` | unread, read, group; used by the Notifications screen with live items | notifications |
| PersonRow | `person_row` | badge, action, framed or plain | courses, course details |
| QuestionContent | `question_content` | parts, marks and CLO, difficulty, similarity note | teacher and review cards |
| GripHandle | `grip_handle` | drag up/down or left/right | reordering |
| EditorToolbar | `editor_toolbar` | enabled and disabled tools | editor, review editing |
| CloMultiSelect, CloPickerDialog | `clo_multi_select` | expandable statement; none available | Assign, editor |
| CommentTile, CommentComposer, InfoNote | `comment_widgets` | reply, acknowledge, sending | comments, review |
| ArchivedQuestionCard | `archived_question_card` | with or without copy | archive preview |
| PaperPreviewView | `paper_preview_view` | loading, failed, zoom, page count, print, download | preview, approved PDF |
| AppBanner | `app_banner` | success, caution, error, info | import, details, forms |
| LoadingView, EmptyState, ErrorState, PermissionState | `state_views` | loading, empty, failed, offline, no permission, session ended | every API screen |
| GallerySection, GalleryItem | `gallery_layout` | section title, captioned examples | temporary widget gallery |
| showAppSnackBar | `app_snack_bar` | normal, error, undo; always closes by itself | all roles |
| FooterBar | `footer_bar` | main button, optional second button, busy | workspace, editor |
| FooterMessages | `footer_messages` | errors and notes pinned above the footer | editor |
| RoleShell | `role_shell` | current tab above the bottom bar | every role |
| ProfileView | `profile_view` | card, settings rows, sign out | every Profile tab |
| EditProfileForm | `edit_profile_form` | locked fields, errors, saving, photo busy | edit profile |

### Auth (`auth`)

| Widget | File | Variants and states | Used in |
| --- | --- | --- | --- |
| LoginForm | `login_form` | field errors, wrong credentials, busy, server unreachable | Login |

### Data Cell (`data_cell`)

| Widget | File | Variants and states | Used in |
| --- | --- | --- | --- |
| ImportStepper, UploadDropZone, FileNameRow | `import_widgets` | three steps; empty, chosen, uploading, error | import |
| PreviewTable (tabs: UnderlineTabs) | `preview_table` | edit / delete, invalid row, no rows | workbook preview |
| RowEditDialog | `row_edit_dialog` | busy, error (not drawn in Figma) | workbook preview |
| DatesheetSummaryCard | `datesheet_summary_card` | warnings, errors, confirm disabled or busy (not drawn in Figma) | datesheet |
| SessionSettingsDialog | `session_settings_dialog` | read-only with Close when saving is not supported (gap 5) | profile |
| ImportStartView | `import_start_view` | step 1, Continue disabled | Import tab |
| WorkbookOverview | `workbook_overview` | ready, errors, notes, missing, no rows | workbook preview, All tab |
| PreviewFooter, PageBar | `preview_footer` | confirm disabled; first and last page | workbook preview |
| AppScrollBehavior | `theme/app_scroll_behavior` | mouse drag scrolls sideways in Chrome | whole app |

### HOD (`hod`)

| Widget | File | Variants and states | Used in |
| --- | --- | --- | --- |
| SetterAssignmentForm | `setter_assignment_form` | teacher and CLOs per exam; setter or CLOs locked; not planned (Plan exam); no teachers | Assign |
| CloRuleList | `clo_rule_list` | Request Changes / Approved, each can be disabled; note line (gap 6) | CLO Rules |
| PlanExamDialog | `plan_exam_dialog` | total marks and duration; busy; server error | Assign |

### Teacher (`teacher`)

| Widget | File | Variants and states | Used in |
| --- | --- | --- | --- |
| PaperInfoCard | `paper_info_card` | with or without Add Question | workspace |
| TotalMarksBar | `total_marks_bar` | read-only with note (gap 23), disabled tools (gap 2) | workspace |
| WorkspaceCard | `workspace_card` | Full Paper / Extra tabs, summary, chips, pager | workspace |
| QuestionChipStrip, QuestionPager | `question_chip_strip` | selected, reorder, add | workspace, editor |
| QuestionCard, NewQuestionCard, AssignedQuestionCard | `question_card` | view, new (Create myself / Assign), assigned (Change, remove; "Write question" for the assignee), extra (Move to Paper) | workspace, draft preview |
| QuestionFields, QuestionPartEditor, DashedAddButton | `question_editor_widgets` | total from parts, parts and sub-parts, reorder, locked structure | editor |
| QuestionImages | `question_images` | loading placeholder, with or without remove | editor, workspace, preview |
| DifficultySelector | `difficulty_selector` | Easy, Med, Hard, read-only | editor |
| RemoveQuestionSheet | `remove_question_sheet` | Move to Extras, Delete, Cancel | workspace |
| WishCard, AddWishDialog | `wish_widgets` | validation (gap 1) | wishlist |
| TrashCard | `trash_card` | restoring | trash |
| CoverageSheet | `coverage_sheet` | search, all sections, tri-state, locked, section state line | Topics |
| CloManagerSheet | `clo_manager_sheet` | add, edit, save; delete only unsaved (gap 3); proposal tick boxes; confirmed wording frozen | CLO |
| CourseDetailsSheet | `course_details_sheet` | three tabs, drafting readiness, empty states; no reminder button for teachers (gap 8) | course info |
| SimilaritySheet | `similarity_sheet` | calculating, error, no matches, Exact / Similar wording switch, teachers list, per-match sentences | workspace, review |
| SubmissionChecklistSheet | `submission_checklist_sheet` | loading, passed, failed, stale, refusal message, Similarity Report button | Proceed to Decision |
| ArchiveSourceCard, PasteQuestionCard, PasteImpactCard | `archive_widgets` | past paper row; copied question (edit, remove, problems); marks impact with instructions tick box | Past Papers sheet, Paste Preview |

### Director and Acting Director (`director`)

| Widget | File | Variants and states | Used in |
| --- | --- | --- | --- |
| ReviewQuestionCard, ReviewActionBar | `review_question_card` | view, editing, commenting; disabled actions | review sheet |
| CourseTeachersCard | `course_teachers_card` | shown / hidden, no teachers | Courses |
| ReceiptSheet | `receipt_sheet` (data_cell) | delivered-by (setter preselected), remarks, busy, error | Data Cell Submit |
| ReviewPanel (screen file `review_panel`), ArchivedPapersTab (`screens/shared/archived_tab`) | screens | review sheet with comment/edit/approve/request changes; archived list | Director home, Teacher Archived |
| NoHandoverCard, ActiveHandoverCard, HandoverHistoryRow | `handover_widgets` | none, active, history | Role Handover |
| HandoverFormSheet | `handover_form_sheet` | date rule, busy, error | Role Handover |

## 7. Gaps and questions to settle before the related step

These were checked against the current API controllers and models.

| # | Gap | Affects |
| --- | --- | --- |
| 1 | Wishlist has a database table but **no API endpoint**. Decided: the menu item stays and says it is not available yet | Step 13 |
| 2 | No undo / redo endpoint. The icons are shown greyed; Remove, Move and Delete offer "Undo" | Step 13 |
| 3 | No endpoint to delete a CLO. Only a CLO added in the open sheet and not yet saved can be removed | Step 12 |
| 4 | Assigning one question is built (`question_assignment_proposal.md`) but the main database still needs `002_QuestionAssignment.sql`. Chips cannot be dragged while a question is assigned and unwritten | Step 13 |
| 5 | Session Settings (Year + Session): the current exam changes only through datesheet **Confirm & Set Current**. Decided: the dialog is read-only | Steps 7 and 10 |
| 6 | HOD CLO Rules "Approved / Request Changes": the API saves the HOD's CLO selection; there is no request-changes action. Decided: "Request Changes" lets the HOD choose and save the CLOs; nothing goes back to the teacher, and the screen says so | Step 11 |
| 7 | Archived Papers tab lists all papers: the archive API works only from an open draft. Resolved (Option 1): the tab shows past approved papers of courses that have a draft, with session/exam filters and search; no Rejected filter or teacher search | Steps 14 and 15 |
| 8 | "Send Reminder" for unmarked topics: paper reminders are Director only. Decided: hidden for teachers | Step 12 |
| 9 | Edit Profile: the API saves only name, phone and photo. Decided: email, department and designation are shown locked | Step 7 |
| 10 | The API creates PDFs only for approved papers. Decided: Preview is a read-only list of the Full Paper, labelled as a draft | Step 13 |
| 11 | Question text is a single string, so formatting tools are greyed. Paste works; the image tool attaches PNG, JPEG or WebP up to 5 MB (setter only) | Step 13 |
| 12 | Resolved in Step 6: the API allows localhost origins in Development | Step 6 |
| 13 | The Data Cell list of received papers has no course title or session name, and Data Cell sees only approved papers. The home shows every approved paper (not only the current exam); received cards show the course code | Steps 7 and 16 |
| 14 | Workbook preview: Figma shows one table; the API returns 15 sheets. Added sheet tabs, an All tab, row filters and 20 rows per page. The row edit dialog is not drawn in Figma | Step 8 |
| 15 | Import Summary: Figma lists Users, Courses and Enrollments. The API returns total records added and role requests, so the dialog shows records added, new accounts, new courses, rows already saved and role requests | Step 9 |
| 16 | Datesheet: Figma uses one upload box and draws no datesheet preview. Added an Academic Data / Date Sheet switch, a preview screen and a result dialog | Step 10 |
| 17 | The API has no datesheet history endpoint, so the app shows no history | Step 10 |
| 18 | A Final exam may not be planned yet, and Figma draws no way to plan it. Decided: the Final row offers "Plan exam" with a small dialog (total marks, duration) | Step 11 |
| 19 | HOD Home "Review" and the course "i" button show "not connected yet"; the CLO Rules list shows one card per course exam that has proposed or confirmed CLOs | Steps 11 and 15 |
| 20 | "Manage CLOs" draws no way to propose CLOs for an exam. Decided: each CLO has a "Propose for this exam" tick box saved with "Save CLO changes". A proposal cannot be emptied through the API | Step 12 |
| 21 | Coverage is saved as submitted topics. A ticked topic covers its subtopics; the app has no "in progress" control and keeps such records unchanged | Step 12 |
| 22 | Archived, notifications, the editor's Comments tab and "Proceed to Decision" show "not connected yet" | Steps 14, 15 and 17 |
| 23 | "Set Total Marks" cannot be saved: the HOD sets the total. Decided: shown read-only with a note | Step 13 |
| 24 | Fixed: the approved PDF prints a question without parts once. PDFs already generated are stored files and do not change | Step 13 |
| 25 | Images are attached to the whole question. A part that already has an image keeps it, and then parts cannot be added, removed or reordered | Step 13 |

Each gap needs your choice: leave the control out, show it disabled, or request a backend change.
| 23 | Step 15: the Director's Archived tab reuses the same approved-papers list (no Rejected filter, no teacher search) | Step 15 |
| 24 | Step 15: an Acting Director cannot list all courses (planning list is role-filtered), so Home shows only the review queue and Courses shows their own courses | Step 15 |
| 25 | Step 15: no API for the Director to delete or reorder questions in review; only comment and edit (edit asks for a reason and starts a new revision needing fresh CLO checks) | Step 15 |
| 26 | Step 15: HOD review is still a placeholder; EXIT of the Acting Director is on the Home tab header only | Step 15 |
| 27 | Step 16: the API lets only the setter, the department's HOD and the Director (or Acting Director) open the approved PDF; Data Cell cannot, so Data Cell only records receipt. "View PDF" is on Director and setter Teacher cards; HOD and Acting Director have no entry yet | Step 16 |
| 28 | Step 16: Print and Download in the PDF viewer stay disabled (no browser download or print hook without extra packages) | Step 16 |
| 29 | Step 17: live notifications use SignalR with the session id as token. Sessions live in server memory, so a server restart ends them: the app returns to Login with the server's message. Reconnect after a short network break re-reads the unread count and list | Step 17 |
| 30 | Step 17: the Comments tab (teacher editor) lists Director comments and "OK" resolves them; replies are not offered (no reply parameter in the comment API) and the tab is reachable only while the paper is editable | Step 17 |
