using System.Globalization;
using System.Net.Mail;
using WebAPIs.Models.AcademicImport;
using S = WebAPIs.Services.AcademicImport.AcademicWorkbookSchema;

namespace WebAPIs.Services.AcademicImport;

// * Row-level validation of an academic workbook preview
// ? Mirrors the checks in dbo.usp_PublishAcademicWorkbook and adds type, length and reference checks,
// ? so Data Cell sees every problem before publishing instead of one SQL error at a time.
// ! Read-only: works on in-memory rows and a snapshot of existing records.
public class AcademicWorkbookValidator
{
    private const int MinimumPasswordLength = 6;
    private const int MaximumPasswordLength = 128;

    // ? Exam types used by the database procedures (Final is compared exactly)
    private static readonly string[] ExamTypes = { "Mid", "Final" };

    // ? Roles the import grants directly; other roles are requests for the Director
    private const string TeacherRole = "TEACHER";
    private const string HodRole = "HOD";

    private static string Key(params string?[] parts) => ExistingAcademicData.Key(parts);

    // * Collects the result of checking one row
    private class RowCheck
    {
        public PreviewRow Row { get; }
        public PreviewRowResponse Response { get; } = new PreviewRowResponse();
        public bool IsExisting { get; set; }
        public bool IsRequest { get; set; }

        public RowCheck(PreviewRow row, string sheetName)
        {
            Row = row;
            Response.RowNumber = row.RowNumber;
            foreach (string column in S.GetVisibleColumns(sheetName))
            {
                Response.Values[column] = row.Values.TryGetValue(column, out string? value) ? value : "";
            }

            if (sheetName == S.Accounts)
            {
                Response.PasswordProvided = row.PasswordHash != null;
            }

            // ! Formulas are never imported
            foreach (string column in row.FormulaColumns)
            {
                Error(column, "Formula cells are not imported. Replace the formula with its value.");
            }
        }

        public string Get(string column)
        {
            return Row.Values.TryGetValue(column, out string? value) ? value.Trim() : "";
        }

        public void Error(string? column, string message)
        {
            Response.Errors.Add(new PreviewMessage(column, message));
        }

        public void Warn(string? column, string message)
        {
            Response.Warnings.Add(new PreviewMessage(column, message));
        }

        // * Required text with a maximum length
        public string Required(string column, int maxLength)
        {
            string value = Get(column);
            if (value.Length == 0)
            {
                Error(column, $"{column} is required.");
            }
            else if (value.Length > maxLength)
            {
                Error(column, $"{column} is limited to {maxLength} characters.");
            }

            return value;
        }

        // * Optional text with a maximum length
        public string Optional(string column, int maxLength)
        {
            string value = Get(column);
            if (value.Length > maxLength)
            {
                Error(column, $"{column} is limited to {maxLength} characters.");
            }

            return value;
        }

        // * Whole number in a range; returns null when blank or invalid
        public int? WholeNumber(string column, bool required, int minimum, int maximum)
        {
            string value = Get(column);
            if (value.Length == 0)
            {
                if (required)
                {
                    Error(column, $"{column} is required.");
                }

                return null;
            }

            if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int number))
            {
                Error(column, $"{column} must be a whole number.");
                return null;
            }

            if (number < minimum || number > maximum)
            {
                Error(column, $"{column} must be between {minimum} and {maximum}.");
                return null;
            }

            return number;
        }

        // * Date written as yyyy-MM-dd
        public DateOnly? Date(string column, bool required)
        {
            string value = Get(column);
            if (value.Length == 0)
            {
                if (required)
                {
                    Error(column, $"{column} is required.");
                }

                return null;
            }

            if (!DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly date))
            {
                Error(column, $"{column} must be a date written as yyyy-MM-dd.");
                return null;
            }

            return date;
        }

        // * Date and optional time written as yyyy-MM-dd or yyyy-MM-dd HH:mm
        public DateTime? DateTimeValue(string column)
        {
            string value = Get(column);
            if (value.Length == 0)
            {
                return null;
            }

            string[] formats = { "yyyy-MM-dd", "yyyy-MM-dd HH:mm", "yyyy-MM-dd HH:mm:ss" };
            if (!DateTime.TryParseExact(value, formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime result))
            {
                Error(column, $"{column} must be written as yyyy-MM-dd or yyyy-MM-dd HH:mm.");
                return null;
            }

            return result;
        }
    }

    // * Natural keys found in the workbook itself, used for cross-sheet references
    private class WorkbookKeys
    {
        public HashSet<string> Departments { get; } = NewSet();
        public HashSet<string> Programs { get; } = NewSet();
        public Dictionary<string, string> StaffEmailByNumber { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, string> StaffNameByNumber { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> StaffWithEmail { get; } = NewSet();
        public Dictionary<string, int> AccountRowsByStaffEmail { get; } = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> Sessions { get; } = NewSet();
        public HashSet<string> ExamCycles { get; } = NewSet();
        public HashSet<string> Courses { get; } = NewSet();
        public Dictionary<string, int> TopicTitleCounts { get; } = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, string> TopicParents { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> Sections { get; } = NewSet();
        public HashSet<string> Offerings { get; } = NewSet();
        public HashSet<string> OfferingSections { get; } = NewSet();

        private static HashSet<string> NewSet() => new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    }

    public AcademicWorkbookPreviewResponse Validate(AcademicWorkbookPreview preview, Dictionary<string, List<PreviewRow>> sheets, ExistingAcademicData existing)
    {
        WorkbookKeys keys = CollectKeys(sheets);

        AcademicWorkbookPreviewResponse response = new AcademicWorkbookPreviewResponse();
        response.PreviewId = preview.PreviewId;
        response.FileName = preview.FileName;
        response.FileSizeBytes = preview.FileSizeBytes;
        response.UploadedAtUtc = preview.UploadedAtUtc;
        response.ExpiresAtUtc = preview.ExpiresAtUtc;
        response.WorkbookErrors = new List<string>(preview.WorkbookErrors);

        foreach (string sheetName in S.SheetOrder)
        {
            List<PreviewRow> rows = sheets.TryGetValue(sheetName, out List<PreviewRow>? found) ? found : new List<PreviewRow>();
            List<RowCheck> checks = new List<RowCheck>();
            foreach (PreviewRow row in rows)
            {
                checks.Add(new RowCheck(row, sheetName));
            }

            CheckSheet(sheetName, checks, keys, existing);

            PreviewSheetResponse sheet = BuildSheetResponse(sheetName, checks);
            sheet.PresentInFile = preview.SheetsInFile.Contains(sheetName);
            response.Sheets.Add(sheet);
        }

        // * Totals across all sheets
        foreach (PreviewSheetResponse sheet in response.Sheets)
        {
            response.Summary.TotalRows += sheet.RowCount;
            response.Summary.NewRows += sheet.NewCount;
            response.Summary.ExistingRows += sheet.ExistingCount;
            response.Summary.ErrorRows += sheet.ErrorCount;
            response.Summary.WarningRows += sheet.WarningCount;
            if (sheet.PresentInFile)
            {
                response.Summary.SheetCount++;
            }
        }

        response.CanPublish = response.WorkbookErrors.Count == 0 && response.Summary.ErrorRows == 0 && response.Summary.TotalRows > 0;
        return response;
    }

    private void CheckSheet(string sheetName, List<RowCheck> checks, WorkbookKeys keys, ExistingAcademicData existing)
    {
        switch (sheetName)
        {
            case S.Departments: CheckDepartments(checks, existing); break;
            case S.Programs: CheckPrograms(checks, keys, existing); break;
            case S.Staff: CheckStaff(checks, keys, existing); break;
            case S.Accounts: CheckAccounts(checks, keys, existing); break;
            case S.UserRoles: CheckUserRoles(checks, keys, existing); break;
            case S.Sessions: CheckSessions(checks, existing); break;
            case S.ExamCycles: CheckExamCycles(checks, keys, existing); break;
            case S.Courses: CheckCourses(checks, keys, existing); break;
            case S.Topics: CheckTopics(checks, keys, existing); break;
            case S.Clos: CheckClos(checks, keys, existing); break;
            case S.Sections: CheckSections(checks, keys, existing); break;
            case S.Offerings: CheckOfferings(checks, keys, existing); break;
            case S.OfferingSections: CheckOfferingSections(checks, keys, existing); break;
            case S.Teaching: CheckTeaching(checks, keys, existing); break;
            case S.CourseExams: CheckCourseExams(checks, keys, existing); break;
        }
    }

    // * Gather every key the workbook defines, so references to other sheets can be checked
    private static WorkbookKeys CollectKeys(Dictionary<string, List<PreviewRow>> sheets)
    {
        WorkbookKeys keys = new WorkbookKeys();

        foreach (PreviewRow row in RowsOf(sheets, S.Departments))
        {
            AddIfPresent(keys.Departments, Value(row, "department_code"));
        }

        foreach (PreviewRow row in RowsOf(sheets, S.Programs))
        {
            AddIfPresent(keys.Programs, Value(row, "program_code"));
        }

        foreach (PreviewRow row in RowsOf(sheets, S.Staff))
        {
            string staffNumber = Value(row, "staff_number");
            string email = Value(row, "email");
            if (staffNumber.Length > 0 && !keys.StaffEmailByNumber.ContainsKey(staffNumber))
            {
                keys.StaffEmailByNumber[staffNumber] = email;
                keys.StaffNameByNumber[staffNumber] = Value(row, "full_name");
            }

            if (staffNumber.Length > 0 && email.Length > 0)
            {
                keys.StaffWithEmail.Add(Key(staffNumber, email));
            }
        }

        foreach (PreviewRow row in RowsOf(sheets, S.Accounts))
        {
            string key = Key(Value(row, "staff_number"), Value(row, "email"));
            keys.AccountRowsByStaffEmail[key] = keys.AccountRowsByStaffEmail.TryGetValue(key, out int count) ? count + 1 : 1;
        }

        foreach (PreviewRow row in RowsOf(sheets, S.Sessions))
        {
            AddIfPresent(keys.Sessions, Value(row, "session_name"));
        }

        foreach (PreviewRow row in RowsOf(sheets, S.ExamCycles))
        {
            keys.ExamCycles.Add(Key(Value(row, "session_name"), Value(row, "exam_type")));
        }

        foreach (PreviewRow row in RowsOf(sheets, S.Courses))
        {
            AddIfPresent(keys.Courses, Value(row, "course_code"));
        }

        foreach (PreviewRow row in RowsOf(sheets, S.Topics))
        {
            string titleKey = Key(Value(row, "course_code"), Value(row, "version_number"), Value(row, "topic_title"));
            keys.TopicTitleCounts[titleKey] = keys.TopicTitleCounts.TryGetValue(titleKey, out int count) ? count + 1 : 1;
            if (!keys.TopicParents.ContainsKey(titleKey))
            {
                keys.TopicParents[titleKey] = Value(row, "parent_topic_title");
            }
        }

        foreach (PreviewRow row in RowsOf(sheets, S.Sections))
        {
            keys.Sections.Add(Key(Value(row, "program_code"), Value(row, "session_name"), Value(row, "semester_number"), Value(row, "section_name")));
        }

        foreach (PreviewRow row in RowsOf(sheets, S.Offerings))
        {
            keys.Offerings.Add(Key(Value(row, "course_code"), Value(row, "session_name")));
        }

        foreach (PreviewRow row in RowsOf(sheets, S.OfferingSections))
        {
            keys.OfferingSections.Add(Key(Value(row, "course_code"), Value(row, "session_name"), Value(row, "program_code"), Value(row, "semester_number"), Value(row, "section_name")));
        }

        return keys;
    }

    // ---------- Sheet checks ----------

    private void CheckDepartments(List<RowCheck> checks, ExistingAcademicData existing)
    {
        Dictionary<string, int> seen = NewSeen();
        foreach (RowCheck check in checks)
        {
            string code = check.Required("department_code", 40);
            string name = check.Required("department_name", 200);
            CheckDuplicate(check, seen, Key(code), "department_code", code.Length > 0);

            if (existing.DepartmentNames.TryGetValue(code, out string? existingName))
            {
                check.IsExisting = true;
                if (name.Length > 0 && !string.Equals(existingName, name, StringComparison.Ordinal))
                {
                    check.Warn("department_name", $"Department already exists as '{existingName}'. The existing name is kept.");
                }
            }
        }
    }

    private void CheckPrograms(List<RowCheck> checks, WorkbookKeys keys, ExistingAcademicData existing)
    {
        Dictionary<string, int> seen = NewSeen();
        foreach (RowCheck check in checks)
        {
            string code = check.Required("program_code", 40);
            check.Required("program_name", 200);
            string department = check.Required("department_code", 40);
            CheckDuplicate(check, seen, Key(code), "program_code", code.Length > 0);
            CheckDepartmentKnown(check, "department_code", department, keys, existing);

            if (existing.ProgramCodes.Contains(code))
            {
                check.IsExisting = true;
            }
        }
    }

    private void CheckStaff(List<RowCheck> checks, WorkbookKeys keys, ExistingAcademicData existing)
    {
        Dictionary<string, int> seenNumbers = NewSeen();
        Dictionary<string, int> seenEmails = NewSeen();
        foreach (RowCheck check in checks)
        {
            string staffNumber = check.Required("staff_number", 200);
            string fullName = check.Required("full_name", 200);
            string email = check.Required("email", 256);
            check.Optional("phone_number", 30);
            check.Optional("designation", 100);
            string department = check.Optional("department_code", 40);
            CheckEmailFormat(check, "email", email);
            CheckDuplicate(check, seenNumbers, Key(staffNumber), "staff_number", staffNumber.Length > 0);
            CheckDuplicate(check, seenEmails, Key(email), "email", email.Length > 0);

            string isActive = check.Get("is_active");
            if (isActive.Length > 0 && isActive != "0" && isActive != "1")
            {
                check.Error("is_active", "is_active must be 1 (active), 0 (inactive) or blank (active).");
            }

            if (department.Length > 0)
            {
                CheckDepartmentKnown(check, "department_code", department, keys, existing);
            }

            if (staffNumber.Length == 0 || email.Length == 0)
            {
                continue;
            }

            // ! The same rules the publish procedure enforces against existing accounts
            bool numberExists = existing.StaffEmailByNumber.TryGetValue(staffNumber, out string? existingEmail);
            bool emailExists = existing.StaffNumberByEmail.TryGetValue(email, out string? existingNumber);
            if (numberExists && !string.Equals(existingEmail, email, StringComparison.OrdinalIgnoreCase))
            {
                check.Error("staff_number", $"This staff number already belongs to an account with a different email ({existingEmail}).");
            }
            else if (emailExists && !string.Equals(existingNumber, staffNumber, StringComparison.OrdinalIgnoreCase))
            {
                check.Error("email", $"This email is already used by staff number {existingNumber}.");
            }
            else if (numberExists)
            {
                check.IsExisting = true;
                if (existing.StaffNameByNumber.TryGetValue(staffNumber, out string? existingName)
                    && !string.Equals(existingName, fullName, StringComparison.Ordinal))
                {
                    check.Warn("full_name", $"Account already exists as '{existingName}'. Existing details are kept.");
                }
            }
            else
            {
                // ? A new account needs exactly one Accounts row with the same staff number and email
                int accountRows = keys.AccountRowsByStaffEmail.TryGetValue(Key(staffNumber, email), out int count) ? count : 0;
                if (accountRows == 0)
                {
                    check.Error(null, "Add one Accounts row with the same staff number, email and an initial password for this new account.");
                }
            }
        }
    }

    private void CheckAccounts(List<RowCheck> checks, WorkbookKeys keys, ExistingAcademicData existing)
    {
        Dictionary<string, int> seen = NewSeen();
        foreach (RowCheck check in checks)
        {
            string email = check.Required("email", 256);
            string staffNumber = check.Required("staff_number", 200);
            check.Optional("full_name", 200);
            check.Optional("roles", 200);
            CheckEmailFormat(check, "email", email);
            CheckDuplicate(check, seen, Key(staffNumber, email), "staff_number", staffNumber.Length > 0 && email.Length > 0);

            if (staffNumber.Length == 0 || email.Length == 0)
            {
                continue;
            }

            bool accountExists = existing.StaffEmailByNumber.TryGetValue(staffNumber, out string? existingEmail)
                && string.Equals(existingEmail, email, StringComparison.OrdinalIgnoreCase);
            bool staffRowExists = keys.StaffWithEmail.Contains(Key(staffNumber, email));

            if (accountExists)
            {
                check.IsExisting = true;
                if (check.Row.PasswordHash != null)
                {
                    check.Warn(S.PasswordColumn, "This account already exists. Its password is not changed by the import.");
                }

                continue;
            }

            if (!staffRowExists)
            {
                check.Error("staff_number", "No Staff row or existing account has this staff number and email.");
                continue;
            }

            // ! New accounts need an initial password; only its hash is kept
            if (check.Row.PasswordHash == null)
            {
                check.Error(S.PasswordColumn, "Enter an initial password for this new account.");
            }
            else if (check.Row.PasswordLength < MinimumPasswordLength || check.Row.PasswordLength > MaximumPasswordLength)
            {
                check.Error(S.PasswordColumn, $"The initial password must be {MinimumPasswordLength} to {MaximumPasswordLength} characters.");
            }

            string fullName = check.Get("full_name");
            if (fullName.Length > 0 && keys.StaffNameByNumber.TryGetValue(staffNumber, out string? staffName)
                && !string.Equals(staffName, fullName, StringComparison.Ordinal))
            {
                check.Warn("full_name", $"The Staff sheet names this person '{staffName}'. The Staff sheet value is used.");
            }
        }
    }

    private void CheckUserRoles(List<RowCheck> checks, WorkbookKeys keys, ExistingAcademicData existing)
    {
        Dictionary<string, int> seen = NewSeen();
        foreach (RowCheck check in checks)
        {
            string staffNumber = check.Required("staff_number", 200);
            string roleCode = check.Required("role_code", 40);
            string department = check.Optional("department_code", 40);
            check.DateTimeValue("valid_from");
            CheckDuplicate(check, seen, Key(staffNumber, roleCode, department), "role_code", staffNumber.Length > 0 && roleCode.Length > 0);
            CheckStaffKnown(check, "staff_number", staffNumber, keys, existing);

            if (department.Length > 0)
            {
                CheckDepartmentKnown(check, "department_code", department, keys, existing);
            }

            if (roleCode.Length > 0 && !existing.RoleCodes.Contains(roleCode))
            {
                check.Error("role_code", $"Unknown role '{roleCode}'. Use TEACHER, HOD, DIRECTOR or DATA_CELL.");
                continue;
            }

            if (existing.OpenUserRoles.Contains(Key(staffNumber, roleCode, department)))
            {
                check.IsExisting = true;
                continue;
            }

            // ? The import grants TEACHER only; privileged roles go to the Director as requests
            if (roleCode.Length > 0 && !string.Equals(roleCode, TeacherRole, StringComparison.OrdinalIgnoreCase))
            {
                check.IsRequest = true;
                check.Warn("role_code", $"{roleCode} is a request: the import does not grant it. The Director grants it after publish.");
                if (string.Equals(roleCode, HodRole, StringComparison.OrdinalIgnoreCase) && department.Length == 0)
                {
                    check.Warn("department_code", "An HOD role normally needs a department so its access can be limited.");
                }
            }
        }
    }

    private void CheckSessions(List<RowCheck> checks, ExistingAcademicData existing)
    {
        Dictionary<string, int> seen = NewSeen();
        foreach (RowCheck check in checks)
        {
            string name = check.Required("session_name", 200);
            DateOnly? startsOn = check.Date("starts_on", true);
            DateOnly? endsOn = check.Date("ends_on", true);
            CheckDuplicate(check, seen, Key(name), "session_name", name.Length > 0);

            if (startsOn != null && endsOn != null && endsOn <= startsOn)
            {
                check.Error("ends_on", "ends_on must be after starts_on.");
            }

            if (existing.SessionDates.TryGetValue(name, out string? existingDates))
            {
                check.IsExisting = true;
                string workbookDates = check.Get("starts_on") + " to " + check.Get("ends_on");
                if (!string.Equals(existingDates, workbookDates, StringComparison.Ordinal))
                {
                    check.Warn(null, $"Session already exists with dates {existingDates}. The existing dates are kept.");
                }
            }
        }
    }

    private void CheckExamCycles(List<RowCheck> checks, WorkbookKeys keys, ExistingAcademicData existing)
    {
        Dictionary<string, int> seen = NewSeen();
        foreach (RowCheck check in checks)
        {
            string session = check.Required("session_name", 200);
            string examType = check.Required("exam_type", 40);
            CheckDuplicate(check, seen, Key(session, examType), "exam_type", session.Length > 0 && examType.Length > 0);
            CheckSessionKnown(check, "session_name", session, keys, existing);
            CheckExamType(check, "exam_type", examType);

            if (existing.ExamCycles.Contains(Key(session, examType)))
            {
                check.IsExisting = true;
            }
        }
    }

    private void CheckCourses(List<RowCheck> checks, WorkbookKeys keys, ExistingAcademicData existing)
    {
        Dictionary<string, int> seen = NewSeen();
        foreach (RowCheck check in checks)
        {
            string code = check.Required("course_code", 40);
            string title = check.Required("course_title", 200);

            // ? COURSE.owner_department_id is required in the database
            string department = check.Required("department_code", 40);
            CheckDuplicate(check, seen, Key(code), "course_code", code.Length > 0);
            CheckDepartmentKnown(check, "department_code", department, keys, existing);

            if (existing.CourseTitles.TryGetValue(code, out string? existingTitle))
            {
                check.IsExisting = true;
                if (title.Length > 0 && !string.Equals(existingTitle, title, StringComparison.Ordinal))
                {
                    check.Warn("course_title", $"Course already exists as '{existingTitle}'. The existing title is kept.");
                }
            }
        }
    }

    private void CheckTopics(List<RowCheck> checks, WorkbookKeys keys, ExistingAcademicData existing)
    {
        Dictionary<string, int> seen = NewSeen();
        foreach (RowCheck check in checks)
        {
            string course = check.Required("course_code", 40);
            int? version = check.WholeNumber("version_number", true, 1, 1000);
            string title = check.Required("topic_title", 200);
            check.WholeNumber("week_number", false, 1, 60);
            check.WholeNumber("sort_order", false, 1, 100000);
            string parentTitle = check.Optional("parent_topic_title", 200);
            string versionText = version == null ? check.Get("version_number") : version.Value.ToString();

            CheckDuplicate(check, seen, Key(course, versionText, title, parentTitle), "topic_title", course.Length > 0 && title.Length > 0);
            CheckCourseKnown(check, "course_code", course, keys, existing);

            if (parentTitle.Length > 0)
            {
                CheckTopicParent(check, course, versionText, title, parentTitle, keys, existing);
            }

            if (existing.Topics.Contains(Key(course, versionText, title, parentTitle)))
            {
                check.IsExisting = true;
            }
        }
    }

    // * A parent must be a topic of the same outline, must be unambiguous and must not form a loop
    private static void CheckTopicParent(RowCheck check, string course, string version, string title, string parentTitle, WorkbookKeys keys, ExistingAcademicData existing)
    {
        if (string.Equals(parentTitle, title, StringComparison.OrdinalIgnoreCase))
        {
            check.Error("parent_topic_title", "A topic cannot be its own parent.");
            return;
        }

        string parentKey = Key(course, version, parentTitle);
        int countInWorkbook = keys.TopicTitleCounts.TryGetValue(parentKey, out int count) ? count : 0;
        if (countInWorkbook == 0 && !existing.TopicTitles.Contains(parentKey))
        {
            check.Error("parent_topic_title", $"Parent topic '{parentTitle}' is not a topic of {course} version {version}.");
            return;
        }

        if (countInWorkbook > 1)
        {
            check.Error("parent_topic_title", $"Parent topic '{parentTitle}' appears more than once in this outline, so the parent is ambiguous.");
            return;
        }

        // ? Follow the parent chain; returning to this topic means a loop
        string currentKey = parentKey;
        for (int step = 0; step < 100; step++)
        {
            if (!keys.TopicParents.TryGetValue(currentKey, out string? nextParent) || nextParent.Length == 0)
            {
                return;
            }

            if (string.Equals(nextParent, title, StringComparison.OrdinalIgnoreCase))
            {
                check.Error("parent_topic_title", "The parent chain loops back to this topic.");
                return;
            }

            currentKey = Key(course, version, nextParent);
        }
    }

    private void CheckClos(List<RowCheck> checks, WorkbookKeys keys, ExistingAcademicData existing)
    {
        Dictionary<string, int> seen = NewSeen();
        foreach (RowCheck check in checks)
        {
            string course = check.Required("course_code", 40);
            int? version = check.WholeNumber("version_number", true, 1, 1000);
            string code = check.Required("clo_code", 40);
            check.Required("clo_statement", 4000);
            string versionText = version == null ? check.Get("version_number") : version.Value.ToString();

            CheckDuplicate(check, seen, Key(course, versionText, code), "clo_code", course.Length > 0 && code.Length > 0);
            CheckCourseKnown(check, "course_code", course, keys, existing);

            if (existing.Clos.Contains(Key(course, versionText, code)))
            {
                check.IsExisting = true;
            }
        }
    }

    private void CheckSections(List<RowCheck> checks, WorkbookKeys keys, ExistingAcademicData existing)
    {
        Dictionary<string, int> seen = NewSeen();
        foreach (RowCheck check in checks)
        {
            string program = check.Required("program_code", 40);
            string session = check.Required("session_name", 200);
            int? semester = check.WholeNumber("semester_number", true, 1, 12);
            string section = check.Required("section_name", 200);
            string semesterText = semester == null ? check.Get("semester_number") : semester.Value.ToString();

            string key = Key(program, session, semesterText, section);
            CheckDuplicate(check, seen, key, "section_name", section.Length > 0);
            CheckProgramKnown(check, "program_code", program, keys, existing);
            CheckSessionKnown(check, "session_name", session, keys, existing);

            if (existing.Sections.Contains(key))
            {
                check.IsExisting = true;
            }
        }
    }

    private void CheckOfferings(List<RowCheck> checks, WorkbookKeys keys, ExistingAcademicData existing)
    {
        Dictionary<string, int> seen = NewSeen();
        foreach (RowCheck check in checks)
        {
            string course = check.Required("course_code", 40);
            string session = check.Required("session_name", 200);
            string department = check.Required("lead_department_code", 40);
            int? outlineVersion = check.WholeNumber("outline_version", true, 1, 1000);

            // ? One offering per course and session (UQ_COURSE_OFFERING_1)
            CheckDuplicate(check, seen, Key(course, session), "course_code", course.Length > 0 && session.Length > 0);
            CheckCourseKnown(check, "course_code", course, keys, existing);
            CheckSessionKnown(check, "session_name", session, keys, existing);
            CheckDepartmentKnown(check, "lead_department_code", department, keys, existing);

            if (existing.OfferingOutlineVersions.TryGetValue(Key(course, session), out int existingVersion))
            {
                check.IsExisting = true;
                if (outlineVersion != null && outlineVersion.Value != existingVersion)
                {
                    check.Warn("outline_version", $"This offering already uses outline version {existingVersion}. The existing offering is kept.");
                }
            }
        }
    }

    private void CheckOfferingSections(List<RowCheck> checks, WorkbookKeys keys, ExistingAcademicData existing)
    {
        Dictionary<string, int> seen = NewSeen();
        foreach (RowCheck check in checks)
        {
            string course = check.Required("course_code", 40);
            string session = check.Required("session_name", 200);
            string program = check.Required("program_code", 40);
            int? semester = check.WholeNumber("semester_number", true, 1, 12);
            string section = check.Required("section_name", 200);
            string semesterText = semester == null ? check.Get("semester_number") : semester.Value.ToString();

            string key = Key(course, session, program, semesterText, section);
            CheckDuplicate(check, seen, key, "section_name", course.Length > 0 && section.Length > 0);
            CheckOfferingKnown(check, course, session, keys, existing);
            CheckSectionKnown(check, program, session, semesterText, section, keys, existing);

            if (existing.OfferingSections.Contains(key))
            {
                check.IsExisting = true;
            }
            else if (existing.LockedOfferings.Contains(Key(course, session)))
            {
                check.Error(null, "Coverage is frozen for this offering, so sections cannot be added.");
            }
        }
    }

    private void CheckTeaching(List<RowCheck> checks, WorkbookKeys keys, ExistingAcademicData existing)
    {
        Dictionary<string, int> seen = NewSeen();
        foreach (RowCheck check in checks)
        {
            string course = check.Required("course_code", 40);
            string session = check.Required("session_name", 200);
            string program = check.Required("program_code", 40);
            int? semester = check.WholeNumber("semester_number", true, 1, 12);
            string section = check.Required("section_name", 200);
            string staffNumber = check.Required("staff_number", 200);
            check.DateTimeValue("starts_at");
            string semesterText = semester == null ? check.Get("semester_number") : semester.Value.ToString();

            string offeringSectionKey = Key(course, session, program, semesterText, section);
            CheckDuplicate(check, seen, Key(offeringSectionKey, staffNumber), "staff_number", staffNumber.Length > 0 && section.Length > 0);
            CheckStaffKnown(check, "staff_number", staffNumber, keys, existing);

            if (!keys.OfferingSections.Contains(offeringSectionKey) && !existing.OfferingSections.Contains(offeringSectionKey))
            {
                check.Error("section_name", $"{course} is not linked to section {section} ({program} semester {semesterText}, {session}) in OfferingSections or the database.");
            }

            if (existing.OpenTeaching.Contains(Key(offeringSectionKey, staffNumber)))
            {
                check.IsExisting = true;
            }
            else if (existing.LockedOfferings.Contains(Key(course, session)))
            {
                check.Error(null, "Coverage is frozen for this offering, so teachers cannot be added.");
            }
        }
    }

    private void CheckCourseExams(List<RowCheck> checks, WorkbookKeys keys, ExistingAcademicData existing)
    {
        Dictionary<string, int> seen = NewSeen();
        foreach (RowCheck check in checks)
        {
            string course = check.Required("course_code", 40);
            string session = check.Required("session_name", 200);
            string examType = check.Required("exam_type", 40);
            string configuredBy = check.Optional("configured_by_staff_number", 200);
            check.WholeNumber("duration_minutes", true, 1, 600);
            CheckMarks(check, "required_marks");
            CheckExamType(check, "exam_type", examType);

            CheckDuplicate(check, seen, Key(course, session, examType), "exam_type", course.Length > 0 && examType.Length > 0);
            CheckOfferingKnown(check, course, session, keys, existing);

            string cycleKey = Key(session, examType);
            if (examType.Length > 0 && session.Length > 0 && !keys.ExamCycles.Contains(cycleKey) && !existing.ExamCycles.Contains(cycleKey))
            {
                check.Error("exam_type", $"No {examType} exam cycle for {session} in ExamCycles or the database.");
            }

            if (configuredBy.Length > 0)
            {
                CheckStaffKnown(check, "configured_by_staff_number", configuredBy, keys, existing);
            }

            if (existing.CourseExams.Contains(Key(course, session, examType)))
            {
                check.IsExisting = true;
            }
        }
    }

    // ---------- Shared checks ----------

    private static Dictionary<string, int> NewSeen()
    {
        return new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
    }

    // * Flag a row whose natural key already appeared on an earlier row of the same sheet
    private static void CheckDuplicate(RowCheck check, Dictionary<string, int> seen, string key, string column, bool keyIsComplete)
    {
        if (!keyIsComplete)
        {
            return;
        }

        if (seen.TryGetValue(key, out int firstRow))
        {
            check.Error(column, $"Duplicate of row {firstRow}.");
            return;
        }

        seen[key] = check.Row.RowNumber;
    }

    private static void CheckEmailFormat(RowCheck check, string column, string email)
    {
        if (email.Length == 0)
        {
            return;
        }

        if (!MailAddress.TryCreate(email, out MailAddress? address) || address.Address != email || !email.Contains('.'))
        {
            check.Error(column, $"'{email}' is not a valid email address.");
        }
    }

    private static void CheckExamType(RowCheck check, string column, string examType)
    {
        if (examType.Length > 0 && !ExamTypes.Contains(examType, StringComparer.Ordinal))
        {
            check.Error(column, "exam_type must be Mid or Final.");
        }
    }

    private static void CheckMarks(RowCheck check, string column)
    {
        string value = check.Get(column);
        if (value.Length == 0)
        {
            check.Error(column, $"{column} is required.");
            return;
        }

        if (!decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal marks) || marks <= 0 || marks > 1000)
        {
            check.Error(column, $"{column} must be a number greater than 0 and at most 1000.");
            return;
        }

        if (decimal.Round(marks, 2) != marks)
        {
            check.Error(column, $"{column} can have at most two decimal places.");
        }
    }

    private static void CheckDepartmentKnown(RowCheck check, string column, string code, WorkbookKeys keys, ExistingAcademicData existing)
    {
        if (code.Length > 0 && !keys.Departments.Contains(code) && !existing.DepartmentNames.ContainsKey(code))
        {
            check.Error(column, $"Unknown department code '{code}'. Add it to Departments.");
        }
    }

    private static void CheckProgramKnown(RowCheck check, string column, string code, WorkbookKeys keys, ExistingAcademicData existing)
    {
        if (code.Length > 0 && !keys.Programs.Contains(code) && !existing.ProgramCodes.Contains(code))
        {
            check.Error(column, $"Unknown program code '{code}'. Add it to Programs.");
        }
    }

    private static void CheckSessionKnown(RowCheck check, string column, string name, WorkbookKeys keys, ExistingAcademicData existing)
    {
        if (name.Length > 0 && !keys.Sessions.Contains(name) && !existing.SessionDates.ContainsKey(name))
        {
            check.Error(column, $"Unknown session '{name}'. Add it to Sessions.");
        }
    }

    private static void CheckCourseKnown(RowCheck check, string column, string code, WorkbookKeys keys, ExistingAcademicData existing)
    {
        if (code.Length > 0 && !keys.Courses.Contains(code) && !existing.CourseTitles.ContainsKey(code))
        {
            check.Error(column, $"Unknown course code '{code}'. Add it to Courses.");
        }
    }

    private static void CheckStaffKnown(RowCheck check, string column, string staffNumber, WorkbookKeys keys, ExistingAcademicData existing)
    {
        if (staffNumber.Length > 0 && !keys.StaffEmailByNumber.ContainsKey(staffNumber) && !existing.StaffEmailByNumber.ContainsKey(staffNumber))
        {
            check.Error(column, $"Unknown staff number '{staffNumber}'. Add it to Staff.");
        }
    }

    private static void CheckOfferingKnown(RowCheck check, string course, string session, WorkbookKeys keys, ExistingAcademicData existing)
    {
        if (course.Length == 0 || session.Length == 0)
        {
            return;
        }

        string key = Key(course, session);
        if (!keys.Offerings.Contains(key) && !existing.OfferingOutlineVersions.ContainsKey(key))
        {
            check.Error("course_code", $"{course} has no offering in {session}. Add it to Offerings.");
        }
    }

    private static void CheckSectionKnown(RowCheck check, string program, string session, string semester, string section, WorkbookKeys keys, ExistingAcademicData existing)
    {
        if (program.Length == 0 || session.Length == 0 || section.Length == 0)
        {
            return;
        }

        string key = Key(program, session, semester, section);
        if (!keys.Sections.Contains(key) && !existing.Sections.Contains(key))
        {
            check.Error("section_name", $"Section {section} ({program} semester {semester}, {session}) is not in Sections or the database.");
        }
    }

    // ---------- Response helpers ----------

    private static PreviewSheetResponse BuildSheetResponse(string sheetName, List<RowCheck> checks)
    {
        PreviewSheetResponse sheet = new PreviewSheetResponse();
        sheet.Name = sheetName;
        sheet.Columns = S.GetVisibleColumns(sheetName);
        sheet.RowCount = checks.Count;

        foreach (RowCheck check in checks)
        {
            if (check.Response.Errors.Count > 0)
            {
                check.Response.Status = PreviewRowStatus.Error;
                sheet.ErrorCount++;
            }
            else if (check.IsExisting)
            {
                check.Response.Status = PreviewRowStatus.Existing;
                sheet.ExistingCount++;
            }
            else if (check.IsRequest)
            {
                check.Response.Status = PreviewRowStatus.Request;
            }
            else
            {
                check.Response.Status = PreviewRowStatus.New;
                sheet.NewCount++;
            }

            if (check.Response.Warnings.Count > 0)
            {
                sheet.WarningCount++;
            }

            sheet.Rows.Add(check.Response);
        }

        return sheet;
    }

    private static List<PreviewRow> RowsOf(Dictionary<string, List<PreviewRow>> sheets, string sheetName)
    {
        return sheets.TryGetValue(sheetName, out List<PreviewRow>? rows) ? rows : new List<PreviewRow>();
    }

    private static string Value(PreviewRow row, string column)
    {
        return row.Values.TryGetValue(column, out string? value) ? value.Trim() : "";
    }

    private static void AddIfPresent(HashSet<string> set, string value)
    {
        if (value.Length > 0)
        {
            set.Add(value);
        }
    }
}
