using Microsoft.EntityFrameworkCore;
using WebAPIs.Data;

namespace WebAPIs.Services.AcademicImport;

// * Read-only snapshot of academic records already in the database, keyed by natural keys
// ? The preview uses it to mark rows as existing (reused as they are) and to check references.
// ? Keys ignore case, like the database's default collation.
public class ExistingAcademicData
{
    public Dictionary<string, string> DepartmentNames { get; } = NewMap();
    public HashSet<string> ProgramCodes { get; } = NewSet();
    public Dictionary<string, string> StaffEmailByNumber { get; } = NewMap();
    public Dictionary<string, string> StaffNumberByEmail { get; } = NewMap();
    public Dictionary<string, string> StaffNameByNumber { get; } = NewMap();
    public Dictionary<string, string> SessionDates { get; } = NewMap();
    public HashSet<string> ExamCycles { get; } = NewSet();
    public Dictionary<string, string> CourseTitles { get; } = NewMap();
    public HashSet<string> Outlines { get; } = NewSet();
    public HashSet<string> Topics { get; } = NewSet();
    public HashSet<string> TopicTitles { get; } = NewSet();
    public HashSet<string> Clos { get; } = NewSet();
    public HashSet<string> Sections { get; } = NewSet();
    public Dictionary<string, int> OfferingOutlineVersions { get; } = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
    public HashSet<string> LockedOfferings { get; } = NewSet();
    public HashSet<string> OfferingSections { get; } = NewSet();
    public HashSet<string> OpenTeaching { get; } = NewSet();
    public HashSet<string> CourseExams { get; } = NewSet();
    public HashSet<string> RoleCodes { get; } = NewSet();
    public HashSet<string> OpenUserRoles { get; } = NewSet();

    // * Join key parts into one comparable key
    public static string Key(params string?[] parts)
    {
        List<string> cleaned = new List<string>();
        foreach (string? part in parts)
        {
            cleaned.Add((part ?? "").Trim());
        }

        return string.Join("\u001F", cleaned);
    }

    private static Dictionary<string, string> NewMap()
    {
        return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    }

    private static HashSet<string> NewSet()
    {
        return new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    }

    // * Load the snapshot with read-only (no-tracking) queries
    public static async Task<ExistingAcademicData> LoadAsync(BiitDbContext db)
    {
        ExistingAcademicData data = new ExistingAcademicData();

        // ORIGINAL LINQ (kept for reference)
        // var departments = await db.Departments.AsNoTracking()
        //     .Select(d => new { d.DepartmentCode, d.DepartmentName }).ToListAsync();
        List<DepartmentRow> departments = await db.Database
            .SqlQuery<DepartmentRow>($@"
                SELECT department_code AS DepartmentCode, department_name AS DepartmentName
                FROM dbo.DEPARTMENT")
            .ToListAsync();
        foreach (var department in departments)
        {
            data.DepartmentNames[department.DepartmentCode] = department.DepartmentName;
        }

        // ORIGINAL LINQ (kept for reference)
        // List<string> programCodes = await db.Programs.AsNoTracking().Select(p => p.ProgramCode).ToListAsync();
        List<string> programCodes = await db.Database
            .SqlQuery<string>($@"
                SELECT program_code AS Value FROM dbo.PROGRAM")
            .ToListAsync();
        foreach (string code in programCodes)
        {
            data.ProgramCodes.Add(code);
        }

        // ! Only identifying columns are read; password hashes stay in the database
        // ORIGINAL LINQ (kept for reference)
        // var staff = await db.AppUsers.AsNoTracking()
        //     .Select(u => new { u.StaffNumber, u.Email, u.FullName }).ToListAsync();
        List<StaffRow> staff = await db.Database
            .SqlQuery<StaffRow>($@"
                SELECT staff_number AS StaffNumber, email AS Email, full_name AS FullName
                FROM dbo.APP_USER")
            .ToListAsync();
        foreach (var person in staff)
        {
            data.StaffEmailByNumber[person.StaffNumber] = person.Email;
            data.StaffNumberByEmail[person.Email] = person.StaffNumber;
            data.StaffNameByNumber[person.StaffNumber] = person.FullName;
        }

        // ORIGINAL LINQ (kept for reference)
        // var sessions = await db.AcademicSessions.AsNoTracking()
        //     .Select(s => new { s.SessionName, s.StartsOn, s.EndsOn }).ToListAsync();
        List<SessionRow> sessions = await db.Database
            .SqlQuery<SessionRow>($@"
                SELECT session_name AS SessionName, starts_on AS StartsOn, ends_on AS EndsOn
                FROM dbo.ACADEMIC_SESSION")
            .ToListAsync();
        foreach (var session in sessions)
        {
            data.SessionDates[session.SessionName] = session.StartsOn.ToString("yyyy-MM-dd") + " to " + session.EndsOn.ToString("yyyy-MM-dd");
        }

        // ORIGINAL LINQ (kept for reference)
        // var cycles = await db.ExamCycles.AsNoTracking()
        //     .Select(c => new { c.Session.SessionName, c.ExamType }).ToListAsync();
        List<ExamCycleRow> cycles = await db.Database
            .SqlQuery<ExamCycleRow>($@"
                SELECT s.session_name AS SessionName, c.exam_type AS ExamType
                FROM dbo.EXAM_CYCLE AS c
                INNER JOIN dbo.ACADEMIC_SESSION AS s ON s.session_id = c.session_id")
            .ToListAsync();
        foreach (var cycle in cycles)
        {
            data.ExamCycles.Add(Key(cycle.SessionName, cycle.ExamType));
        }

        // ORIGINAL LINQ (kept for reference)
        // var courses = await db.Courses.AsNoTracking()
        //     .Select(c => new { c.CourseCode, c.CourseTitle }).ToListAsync();
        List<CourseRow> courses = await db.Database
            .SqlQuery<CourseRow>($@"
                SELECT course_code AS CourseCode, course_title AS CourseTitle
                FROM dbo.COURSE")
            .ToListAsync();
        foreach (var course in courses)
        {
            data.CourseTitles[course.CourseCode] = course.CourseTitle;
        }

        // ORIGINAL LINQ (kept for reference)
        // var outlines = await db.CourseOutlines.AsNoTracking()
        //     .Select(o => new { o.Course.CourseCode, o.VersionNumber }).ToListAsync();
        List<OutlineRow> outlines = await db.Database
            .SqlQuery<OutlineRow>($@"
                SELECT c.course_code AS CourseCode, o.version_number AS VersionNumber
                FROM dbo.COURSE_OUTLINE AS o
                INNER JOIN dbo.COURSE AS c ON c.course_id = o.course_id")
            .ToListAsync();
        foreach (var outline in outlines)
        {
            data.Outlines.Add(Key(outline.CourseCode, outline.VersionNumber.ToString()));
        }

        // ? A topic is identified by outline, title and parent title (UQ_TOPIC_1)
        // ORIGINAL LINQ (kept for reference)
        // var topics = await (
        //     from topic in db.Topics.AsNoTracking()
        //     join parent in db.Topics.AsNoTracking() on topic.ParentTopicId equals parent.TopicId into parents
        //     from parent in parents.DefaultIfEmpty()
        //     select new
        //     {
        //         topic.Outline.Course.CourseCode,
        //         topic.Outline.VersionNumber,
        //         topic.TopicTitle,
        //         ParentTitle = parent == null ? "" : parent.TopicTitle
        //     }).ToListAsync();
        List<TopicRow> topics = await db.Database
            .SqlQuery<TopicRow>($@"
                SELECT
                    c.course_code AS CourseCode,
                    o.version_number AS VersionNumber,
                    t.topic_title AS TopicTitle,
                    CASE WHEN parent.topic_id IS NULL THEN N'' ELSE parent.topic_title END AS ParentTitle
                FROM dbo.TOPIC AS t
                LEFT JOIN dbo.TOPIC AS parent ON parent.topic_id = t.parent_topic_id
                INNER JOIN dbo.COURSE_OUTLINE AS o ON o.outline_id = t.outline_id
                INNER JOIN dbo.COURSE AS c ON c.course_id = o.course_id")
            .ToListAsync();
        foreach (var topic in topics)
        {
            string version = topic.VersionNumber.ToString();
            data.Topics.Add(Key(topic.CourseCode, version, topic.TopicTitle, topic.ParentTitle));
            data.TopicTitles.Add(Key(topic.CourseCode, version, topic.TopicTitle));
        }

        // ORIGINAL LINQ (kept for reference)
        // var clos = await db.Clos.AsNoTracking()
        //     .Select(c => new { c.Outline.Course.CourseCode, c.Outline.VersionNumber, c.CloCode }).ToListAsync();
        List<CloRow> clos = await db.Database
            .SqlQuery<CloRow>($@"
                SELECT c.course_code AS CourseCode, o.version_number AS VersionNumber, clo.clo_code AS CloCode
                FROM dbo.CLO AS clo
                INNER JOIN dbo.COURSE_OUTLINE AS o ON o.outline_id = clo.outline_id
                INNER JOIN dbo.COURSE AS c ON c.course_id = o.course_id")
            .ToListAsync();
        foreach (var clo in clos)
        {
            data.Clos.Add(Key(clo.CourseCode, clo.VersionNumber.ToString(), clo.CloCode));
        }

        // ORIGINAL LINQ (kept for reference)
        // var sections = await db.Sections.AsNoTracking()
        //     .Select(s => new { s.Program.ProgramCode, s.Session.SessionName, s.SemesterNumber, s.SectionName }).ToListAsync();
        List<SectionRow> sections = await db.Database
            .SqlQuery<SectionRow>($@"
                SELECT
                    p.program_code AS ProgramCode,
                    s.session_name AS SessionName,
                    x.semester_number AS SemesterNumber,
                    x.section_name AS SectionName
                FROM dbo.SECTION AS x
                INNER JOIN dbo.PROGRAM AS p ON p.program_id = x.program_id
                INNER JOIN dbo.ACADEMIC_SESSION AS s ON s.session_id = x.session_id")
            .ToListAsync();
        foreach (var section in sections)
        {
            data.Sections.Add(Key(section.ProgramCode, section.SessionName, section.SemesterNumber.ToString(), section.SectionName));
        }

        // ORIGINAL LINQ (kept for reference)
        // var offerings = await db.CourseOfferings.AsNoTracking()
        //     .Select(o => new { o.Course.CourseCode, o.Session.SessionName, o.Outline.VersionNumber }).ToListAsync();
        List<OfferingRow> offerings = await db.Database
            .SqlQuery<OfferingRow>($@"
                SELECT c.course_code AS CourseCode, s.session_name AS SessionName, outline.version_number AS VersionNumber
                FROM dbo.COURSE_OFFERING AS o
                INNER JOIN dbo.COURSE AS c ON c.course_id = o.course_id
                INNER JOIN dbo.ACADEMIC_SESSION AS s ON s.session_id = o.session_id
                INNER JOIN dbo.COURSE_OUTLINE AS outline ON outline.outline_id = o.outline_id")
            .ToListAsync();
        foreach (var offering in offerings)
        {
            data.OfferingOutlineVersions[Key(offering.CourseCode, offering.SessionName)] = offering.VersionNumber;
        }

        // ? An offering is frozen once one of its course exams has locked its coverage scope
        // ORIGINAL LINQ (kept for reference)
        // var locked = await db.CourseExams.AsNoTracking()
        //     .Where(e => e.ScopeLockedAt != null)
        //     .Select(e => new { e.Offering.Course.CourseCode, e.Offering.Session.SessionName }).ToListAsync();
        List<LockedOfferingRow> locked = await db.Database
            .SqlQuery<LockedOfferingRow>($@"
                SELECT c.course_code AS CourseCode, s.session_name AS SessionName
                FROM dbo.COURSE_EXAM AS e
                INNER JOIN dbo.COURSE_OFFERING AS o ON o.offering_id = e.offering_id
                INNER JOIN dbo.COURSE AS c ON c.course_id = o.course_id
                INNER JOIN dbo.ACADEMIC_SESSION AS s ON s.session_id = o.session_id
                WHERE e.scope_locked_at IS NOT NULL")
            .ToListAsync();
        foreach (var offering in locked)
        {
            data.LockedOfferings.Add(Key(offering.CourseCode, offering.SessionName));
        }

        // ORIGINAL LINQ (kept for reference)
        // var offeringSections = await db.OfferingSections.AsNoTracking()
        //     .Select(os => new
        //     {
        //         os.Offering.Course.CourseCode,
        //         os.Offering.Session.SessionName,
        //         os.Section.Program.ProgramCode,
        //         os.Section.SemesterNumber,
        //         os.Section.SectionName
        //     }).ToListAsync();
        List<OfferingSectionRow> offeringSections = await db.Database
            .SqlQuery<OfferingSectionRow>($@"
                SELECT
                    c.course_code AS CourseCode,
                    s.session_name AS SessionName,
                    p.program_code AS ProgramCode,
                    x.semester_number AS SemesterNumber,
                    x.section_name AS SectionName
                FROM dbo.OFFERING_SECTION AS os
                INNER JOIN dbo.COURSE_OFFERING AS o ON o.offering_id = os.offering_id
                INNER JOIN dbo.COURSE AS c ON c.course_id = o.course_id
                INNER JOIN dbo.ACADEMIC_SESSION AS s ON s.session_id = o.session_id
                INNER JOIN dbo.SECTION AS x ON x.section_id = os.section_id
                INNER JOIN dbo.PROGRAM AS p ON p.program_id = x.program_id")
            .ToListAsync();
        foreach (var os in offeringSections)
        {
            data.OfferingSections.Add(Key(os.CourseCode, os.SessionName, os.ProgramCode, os.SemesterNumber.ToString(), os.SectionName));
        }

        // ? Only current assignments (ends_at IS NULL) count as existing, matching the publish procedure
        // ORIGINAL LINQ (kept for reference)
        // var teaching = await db.TeachingAssignments.AsNoTracking()
        //     .Where(t => t.EndsAt == null)
        //     .Select(t => new
        //     {
        //         t.OfferingSection.Offering.Course.CourseCode,
        //         t.OfferingSection.Offering.Session.SessionName,
        //         t.OfferingSection.Section.Program.ProgramCode,
        //         t.OfferingSection.Section.SemesterNumber,
        //         t.OfferingSection.Section.SectionName,
        //         t.TeacherUser.StaffNumber
        //     }).ToListAsync();
        List<TeachingRow> teaching = await db.Database
            .SqlQuery<TeachingRow>($@"
                SELECT
                    c.course_code AS CourseCode,
                    s.session_name AS SessionName,
                    p.program_code AS ProgramCode,
                    x.semester_number AS SemesterNumber,
                    x.section_name AS SectionName,
                    u.staff_number AS StaffNumber
                FROM dbo.TEACHING_ASSIGNMENT AS t
                INNER JOIN dbo.OFFERING_SECTION AS os ON os.offering_section_id = t.offering_section_id
                INNER JOIN dbo.COURSE_OFFERING AS o ON o.offering_id = os.offering_id
                INNER JOIN dbo.COURSE AS c ON c.course_id = o.course_id
                INNER JOIN dbo.ACADEMIC_SESSION AS s ON s.session_id = o.session_id
                INNER JOIN dbo.SECTION AS x ON x.section_id = os.section_id
                INNER JOIN dbo.PROGRAM AS p ON p.program_id = x.program_id
                INNER JOIN dbo.APP_USER AS u ON u.user_id = t.teacher_user_id
                WHERE t.ends_at IS NULL")
            .ToListAsync();
        foreach (var t in teaching)
        {
            data.OpenTeaching.Add(Key(t.CourseCode, t.SessionName, t.ProgramCode, t.SemesterNumber.ToString(), t.SectionName, t.StaffNumber));
        }

        // ORIGINAL LINQ (kept for reference)
        // var exams = await db.CourseExams.AsNoTracking()
        //     .Select(e => new { e.Offering.Course.CourseCode, e.Offering.Session.SessionName, e.ExamCycle.ExamType }).ToListAsync();
        List<CourseExamRow> exams = await db.Database
            .SqlQuery<CourseExamRow>($@"
                SELECT c.course_code AS CourseCode, s.session_name AS SessionName, cycle.exam_type AS ExamType
                FROM dbo.COURSE_EXAM AS e
                INNER JOIN dbo.COURSE_OFFERING AS o ON o.offering_id = e.offering_id
                INNER JOIN dbo.COURSE AS c ON c.course_id = o.course_id
                INNER JOIN dbo.ACADEMIC_SESSION AS s ON s.session_id = o.session_id
                INNER JOIN dbo.EXAM_CYCLE AS cycle ON cycle.exam_cycle_id = e.exam_cycle_id")
            .ToListAsync();
        foreach (var exam in exams)
        {
            data.CourseExams.Add(Key(exam.CourseCode, exam.SessionName, exam.ExamType));
        }

        // ORIGINAL LINQ (kept for reference)
        // List<string> roleCodes = await db.Roles.AsNoTracking().Select(r => r.RoleCode).ToListAsync();
        List<string> roleCodes = await db.Database
            .SqlQuery<string>($@"
                SELECT role_code AS Value FROM dbo.ROLE")
            .ToListAsync();
        foreach (string code in roleCodes)
        {
            data.RoleCodes.Add(code);
        }

        // ORIGINAL LINQ (kept for reference)
        // var userRoles = await db.UserRoles.AsNoTracking()
        //     .Where(ur => ur.ValidUntil == null)
        //     .Select(ur => new
        //     {
        //         ur.User.StaffNumber,
        //         ur.Role.RoleCode,
        //         DepartmentCode = ur.Department == null ? "" : ur.Department.DepartmentCode
        //     }).ToListAsync();
        List<UserRoleRow> userRoles = await db.Database
            .SqlQuery<UserRoleRow>($@"
                SELECT
                    u.staff_number AS StaffNumber,
                    r.role_code AS RoleCode,
                    CASE WHEN d.department_id IS NULL THEN N'' ELSE d.department_code END AS DepartmentCode
                FROM dbo.USER_ROLE AS ur
                INNER JOIN dbo.APP_USER AS u ON u.user_id = ur.user_id
                INNER JOIN dbo.ROLE AS r ON r.role_id = ur.role_id
                LEFT JOIN dbo.DEPARTMENT AS d ON d.department_id = ur.department_id
                WHERE ur.valid_until IS NULL")
            .ToListAsync();
        foreach (var userRole in userRoles)
        {
            data.OpenUserRoles.Add(Key(userRole.StaffNumber, userRole.RoleCode, userRole.DepartmentCode));
        }

        return data;
    }

    // * The rows returned by the queries above
    private class DepartmentRow
    {
        public string DepartmentCode { get; set; } = null!;

        public string DepartmentName { get; set; } = null!;
    }

    private class StaffRow
    {
        public string StaffNumber { get; set; } = null!;

        public string Email { get; set; } = null!;

        public string FullName { get; set; } = null!;
    }

    private class SessionRow
    {
        public string SessionName { get; set; } = null!;

        public DateOnly StartsOn { get; set; }

        public DateOnly EndsOn { get; set; }
    }

    private class ExamCycleRow
    {
        public string SessionName { get; set; } = null!;

        public string ExamType { get; set; } = null!;
    }

    private class CourseRow
    {
        public string CourseCode { get; set; } = null!;

        public string CourseTitle { get; set; } = null!;
    }

    private class OutlineRow
    {
        public string CourseCode { get; set; } = null!;

        public int VersionNumber { get; set; }
    }

    private class TopicRow
    {
        public string CourseCode { get; set; } = null!;

        public int VersionNumber { get; set; }

        public string TopicTitle { get; set; } = null!;

        public string ParentTitle { get; set; } = null!;
    }

    private class CloRow
    {
        public string CourseCode { get; set; } = null!;

        public int VersionNumber { get; set; }

        public string CloCode { get; set; } = null!;
    }

    private class SectionRow
    {
        public string ProgramCode { get; set; } = null!;

        public string SessionName { get; set; } = null!;

        public int SemesterNumber { get; set; }

        public string SectionName { get; set; } = null!;
    }

    private class OfferingRow
    {
        public string CourseCode { get; set; } = null!;

        public string SessionName { get; set; } = null!;

        public int VersionNumber { get; set; }
    }

    private class LockedOfferingRow
    {
        public string CourseCode { get; set; } = null!;

        public string SessionName { get; set; } = null!;
    }

    private class OfferingSectionRow
    {
        public string CourseCode { get; set; } = null!;

        public string SessionName { get; set; } = null!;

        public string ProgramCode { get; set; } = null!;

        public int SemesterNumber { get; set; }

        public string SectionName { get; set; } = null!;
    }

    private class TeachingRow
    {
        public string CourseCode { get; set; } = null!;

        public string SessionName { get; set; } = null!;

        public string ProgramCode { get; set; } = null!;

        public int SemesterNumber { get; set; }

        public string SectionName { get; set; } = null!;

        public string StaffNumber { get; set; } = null!;
    }

    private class CourseExamRow
    {
        public string CourseCode { get; set; } = null!;

        public string SessionName { get; set; } = null!;

        public string ExamType { get; set; } = null!;
    }

    private class UserRoleRow
    {
        public string StaffNumber { get; set; } = null!;

        public string RoleCode { get; set; } = null!;

        public string DepartmentCode { get; set; } = null!;
    }
}
