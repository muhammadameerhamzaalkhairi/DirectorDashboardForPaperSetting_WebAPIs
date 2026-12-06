# BIIT Director's Dashboard: Demo Notes

Verified on 2026-12-06 in Chrome against the isolated test database `BIIT_FYP_PaperSetting_Test` (never the main project database).

## Before the demo

1. Start the test API on `http://localhost:5267` with the connection string pointing at `BIIT_FYP_PaperSetting_Test`.
2. Start the app in Chrome (`flutter run -d chrome`).
3. Sign-in password: shared by all imported test accounts. Ask the project owner. It is not stored in this file or in Git.
4. Server restarts end every session, so sign in again afterwards.

## Accounts

| Role | Name | Email |
|---|---|---|
| Data Cell Officer | Asad Mushtaq | asad.mushtaq@biit.edu.pk |
| Director | Prof. Dr. Jamil Sawar | jamil.sawar@biit.edu.pk |
| HOD (CS) | Prof Dr. Munir Ahmed | munir.ahmed@biit.edu.pk |
| Teacher / setter | Shafiq Gondal | shafiq.gondal@biit.edu.pk |
| Second teacher | Shahid Abid | shahid.abid@biit.edu.pk |
| Acting Director | Dr. Sadaf Gull | sadaf.gull@biit.edu.pk |

HOD: open the "..." menu and choose the first "Switch to H..." role to reach the HOD screens.

## Demo script (about 8 minutes)

Test data: datesheet `scratchpad/dsfiles/final_fall2026.xlsx` (Fall 2026 Final, first paper 2026-12-14, due 2026-12-12 09:00). Course: CAI-361 Artificial Neural Networks & Deep Learning. Choose a course that is still ASSIGNED and unused (see the list below); CAI-361 Final is already consumed in the current test DB.

1. Data Cell: Import, Date Sheet, upload, Confirm & Set Current. Home now shows "Fall 2026 - Final Term".
2. HOD: Assign tab, expand the course, pick the Final-term setter and CLOs, Save Assignment.
3. Teacher (second teacher marks topics first; the setter marks topics in the app): Topics, submit for every section. Workspace, Start drafting.
4. Teacher: add questions totalling the required marks (50), each with a topic and CLO. Proceed to Decision shows the checklist. "CLO checks aligned" stays red until the HOD records the checks. Then Submit Paper.
5. Director: Home, open the card, Review, Approved, Confirm. Card shows "Approved" and View PDF.
6. Director: View PDF shows course, exam and the three questions.
7. Data Cell: expand the card, Submit, choose who delivered, add a remark, Confirm Receipt. Status becomes RECEIVED.

## Results of the final run-through

| Flow | Result |
|---|---|
| Data Cell datesheet upload, preview, Confirm & Set Current (UI) | Passed |
| HOD assigns setter and CLOs (UI) | Passed |
| Teacher topics, start drafting, submit checklist, submit (UI) | Passed |
| Submission blocked until HOD CLO checks are aligned | Passed (correct gate) |
| Director review and Approved, version 2007 approved (UI) | Passed |
| Approved PDF opens with correct content (UI) | Passed |
| Data Cell receipt, status RECEIVED (UI) | Passed |

Done through the API (no screen built or no browser hook yet): Shahid Abid's topic submission, the three questions (the editor itself was verified in earlier steps), and the HOD CLO checks (HOD review screen is still a placeholder).

## Demo blockers and cautions

- No hard blocker found.
- HOD CLO check has no screen yet. Record the checks beforehand (or via the API) or the Teacher cannot submit.
- PDF Print and Download buttons are disabled (no browser hook).
- The test database is consumed for a repeat of the same chain: CAI-361 Final is RECEIVED. Papers CAI-262 and CAI-363 (Final) have no setter and can be used for a second run; CSC-202 Final has setter Dr. Sadaf Gull.
- Data Cell card wording reads "Not Submitted" and "Submit" for an approved paper awaiting receipt.
- Small known issues: Paste Preview keeps its yellow topic warning after a topic is chosen; the Director edit-reason message says "Write a comment first."
- `flutter test` fails in this project (MSVC toolchain). Tests run through a copied folder: 62 pass.
- Backend changes (Assign) and all Flutter files are uncommitted. Nothing has been pushed to GitHub.
