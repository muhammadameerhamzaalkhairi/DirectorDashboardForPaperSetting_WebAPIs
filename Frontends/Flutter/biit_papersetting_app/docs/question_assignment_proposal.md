# Per-question assignment (approved and built, test database only)

Approved 2026-12-04. `Implementation/Backend/Database/002_QuestionAssignment.sql` has been
run on `BIIT_FYP_PaperSetting_Test` only. The main database is unchanged; until the script
runs there the API answers `assignmentsAvailable: false` and Assign stays disabled.

Differences from the proposal below: five existing procedures changed (also
`usp_InsertArchiveQuestion`, which adds to the Full Paper) and one helper function,
`fn_NextSortOrder`, was added. The PDF double-print fix is in
`ApprovedPaperPdfBuilder.cs`.

## Why the current backend cannot do it

- `PAPER_ITEM` needs a written question (`question_version_id` is required), so there is
  nowhere to keep an empty, assigned slot.
- `usp_SaveQuestion` lets only the setter write MAIN questions. Other teachers can add
  EXTRA questions only.
- No endpoint lists who can be assigned.

## Database: one new script `Database/002_QuestionAssignment.sql`

1. New table `QUESTION_ASSIGNMENT`: id, `paper_id`, `assigned_to_user_id`,
   `assigned_by_user_id`, `sort_order` (the slot in the paper), `question_id`
   (empty until the question is written), `assigned_at`, `cancelled_at`.
   One open assignment per slot (filtered unique index).
2. New procedures `usp_AssignQuestion` (create or change) and
   `usp_CancelQuestionAssignment`. Setter only, current draft only, stale version
   refused. The teacher must be an active participant of the paper and not the setter.
   The teacher gets a `QUESTION_ASSIGNED` notification.
3. `usp_SaveQuestion`: new optional `@QuestionAssignmentId`. The assigned teacher may
   then create that MAIN question in its slot, and edit it while the draft is open.
4. `usp_MovePaperItem`, `usp_ReorderPaperItems`, `usp_SetQuestionTrash` and
   `usp_SaveQuestion` skip slot numbers held by open assignments.
5. `GRANT EXECUTE` on the two new procedures to `biit_api_executor`.

No existing column or row is changed or removed.

## API

| Change | Detail |
| --- | --- |
| `GET .../workspace` | adds `assignments` (slot, teacher, mine) and `assignableTeachers` |
| `POST /api/paper-versions/{v}/question-assignments` | `expectedRowVersion`, `teacherUserId` |
| `PUT .../question-assignments/{id}` | the "Change" button |
| `DELETE .../question-assignments/{id}` | the bin on an assigned card |
| `POST .../questions` | optional `questionAssignmentId` |
| Submission checklist | fails while an assignment is still open |

## Two rules to confirm

1. A written assigned question goes straight into Full Paper at its slot.
2. The assigned teacher can keep editing it until the paper is submitted; the setter can
   edit or remove it too.

## Related one-line print fix

A question without parts is stored as one scored part holding the same text as the
question. The approved PDF would print that text twice. `ApprovedPaperPdfBuilder`
should skip the part line when a question has a single part equal to its prompt.

## Testing

Applied first to `BIIT_FYP_PaperSetting_Test` only. Your main database is changed only
after a separate approval.
