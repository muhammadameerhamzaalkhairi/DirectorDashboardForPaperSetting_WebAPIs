namespace WebAPIs.Services.AcademicImport;

// * The sheets and columns the academic workbook must use.
// ? Order matches the database import order in dbo.usp_PublishAcademicWorkbook.
// ! Sheet and column names are also the JSON keys sent to that procedure, so do not rename them.
public static class AcademicWorkbookSchema
{
    // ? Instruction sheet supplied with the template; it is read by people, not imported
    public const string InstructionSheet = "Start Here";

    public const string Departments = "Departments";
    public const string Programs = "Programs";
    public const string Staff = "Staff";
    public const string Accounts = "Accounts";
    public const string UserRoles = "UserRoles";
    public const string Sessions = "Sessions";
    public const string ExamCycles = "ExamCycles";
    public const string Courses = "Courses";
    public const string Topics = "Topics";
    public const string Clos = "CLOs";
    public const string Sections = "Sections";
    public const string Offerings = "Offerings";
    public const string OfferingSections = "OfferingSections";
    public const string Teaching = "Teaching";
    public const string CourseExams = "CourseExams";

    // ! The Accounts password column is write-only: it is hashed on upload and never returned
    public const string PasswordColumn = "password";

    public static readonly string[] SheetOrder =
    {
        Departments, Programs, Staff, Accounts, UserRoles, Sessions, ExamCycles, Courses,
        Topics, Clos, Sections, Offerings, OfferingSections, Teaching, CourseExams
    };

    private static readonly Dictionary<string, string[]> ColumnsBySheet = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        [Departments] = new[] { "department_code", "department_name" },
        [Programs] = new[] { "program_code", "program_name", "department_code" },
        [Staff] = new[] { "staff_number", "full_name", "email", "phone_number", "designation", "department_code", "is_active" },
        [Accounts] = new[] { "email", PasswordColumn, "staff_number", "full_name", "roles" },
        [UserRoles] = new[] { "staff_number", "role_code", "department_code", "valid_from" },
        [Sessions] = new[] { "session_name", "starts_on", "ends_on" },
        [ExamCycles] = new[] { "session_name", "exam_type" },
        [Courses] = new[] { "course_code", "course_title", "department_code" },
        [Topics] = new[] { "course_code", "version_number", "topic_title", "week_number", "parent_topic_title", "sort_order" },
        [Clos] = new[] { "course_code", "version_number", "clo_code", "clo_statement" },
        [Sections] = new[] { "program_code", "session_name", "semester_number", "section_name" },
        [Offerings] = new[] { "course_code", "session_name", "lead_department_code", "outline_version" },
        [OfferingSections] = new[] { "course_code", "session_name", "program_code", "semester_number", "section_name" },
        [Teaching] = new[] { "course_code", "session_name", "program_code", "semester_number", "section_name", "staff_number", "starts_at" },
        [CourseExams] = new[] { "course_code", "session_name", "exam_type", "required_marks", "duration_minutes", "configured_by_staff_number" }
    };

    public static bool IsImportSheet(string sheetName)
    {
        return ColumnsBySheet.ContainsKey(sheetName);
    }

    public static string[] GetColumns(string sheetName)
    {
        return ColumnsBySheet[sheetName];
    }

    // * Columns shown in preview responses (Accounts hides the password column)
    public static List<string> GetVisibleColumns(string sheetName)
    {
        List<string> visible = new List<string>();
        foreach (string column in ColumnsBySheet[sheetName])
        {
            if (sheetName == Accounts && column == PasswordColumn)
            {
                continue;
            }

            visible.Add(column);
        }

        return visible;
    }

    // * Find the schema sheet name for a route value, ignoring case
    public static string? FindSheet(string sheetName)
    {
        foreach (string name in SheetOrder)
        {
            if (string.Equals(name, sheetName, StringComparison.OrdinalIgnoreCase))
            {
                return name;
            }
        }

        return null;
    }
}
