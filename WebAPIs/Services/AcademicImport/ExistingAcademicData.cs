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

        var departments = await db.Departments.AsNoTracking()
            .Select(d => new { d.DepartmentCode, d.DepartmentName }).ToListAsync();
        foreach (var department in departments)
        {
            data.DepartmentNames[department.DepartmentCode] = department.DepartmentName;
        }

        List<string> programCodes = await db.Programs.AsNoTracking().Select(p => p.ProgramCode).ToListAsync();
        foreach (string code in programCodes)
        {
            data.ProgramCodes.Add(code);
        }

        // ! Only identifying columns are read; password hashes stay in the database
        var staff = await db.AppUsers.AsNoTracking()
            .Select(u => new { u.StaffNumber, u.Email, u.FullName }).ToListAsync();
        foreach (var person in staff)
        {
            data.StaffEmailByNumber[person.StaffNumber] = person.Email;
            data.StaffNumberByEmail[person.Email] = person.StaffNumber;
            data.StaffNameByNumber[person.StaffNumber] = person.FullName;
        }

        var sessions = await db.AcademicSessions.AsNoTracking()
            .Select(s => new { s.SessionName, s.StartsOn, s.EndsOn }).ToListAsync();
        foreach (var session in sessions)
        {
            data.SessionDates[session.SessionName] = session.StartsOn.ToString("yyyy-MM-dd") + " to " + session.EndsOn.ToString("yyyy-MM-dd");
        }

        var cycles = await db.ExamCycles.AsNoTracking()
            .Select(c => new { c.Session.SessionName, c.ExamType }).ToListAsync();
        foreach (var cycle in cycles)
        {
            data.ExamCycles.Add(Key(cycle.SessionName, cycle.ExamType));
        }

        var courses = await db.Courses.AsNoTracking()
            .Select(c => new { c.CourseCode, c.CourseTitle }).ToListAsync();
        foreach (var course in courses)
        {
            data.CourseTitles[course.CourseCode] = course.CourseTitle;
        }

        var outlines = await db.CourseOutlines.AsNoTracking()
            .Select(o => new { o.Course.CourseCode, o.VersionNumber }).ToListAsync();
        foreach (var outline in outlines)
        {
            data.Outlines.Add(Key(outline.CourseCode, outline.VersionNumber.ToString()));
        }

        // ? A topic is identified by outline, title and parent title (UQ_TOPIC_1)
        var topics = await (
            from topic in db.Topics.AsNoTracking()
            join parent in db.Topics.AsNoTracking() on topic.ParentTopicId equals parent.TopicId into parents
            from parent in parents.DefaultIfEmpty()
            select new
            {
                topic.Outline.Course.CourseCode,
                topic.Outline.VersionNumber,
                topic.TopicTitle,
                ParentTitle = parent == null ? "" : parent.TopicTitle
            }).ToListAsync();
        foreach (var topic in topics)
        {
            string version = topic.VersionNumber.ToString();
            data.Topics.Add(Key(topic.CourseCode, version, topic.TopicTitle, topic.ParentTitle));
            data.TopicTitles.Add(Key(topic.CourseCode, version, topic.TopicTitle));
        }

        var clos = await db.Clos.AsNoTracking()
            .Select(c => new { c.Outline.Course.CourseCode, c.Outline.VersionNumber, c.CloCode }).ToListAsync();
        foreach (var clo in clos)
        {
            data.Clos.Add(Key(clo.CourseCode, clo.VersionNumber.ToString(), clo.CloCode));
        }

        var sections = await db.Sections.AsNoTracking()
            .Select(s => new { s.Program.ProgramCode, s.Session.SessionName, s.SemesterNumber, s.SectionName }).ToListAsync();
        foreach (var section in sections)
        {
            data.Sections.Add(Key(section.ProgramCode, section.SessionName, section.SemesterNumber.ToString(), section.SectionName));
        }

        var offerings = await db.CourseOfferings.AsNoTracking()
            .Select(o => new { o.Course.CourseCode, o.Session.SessionName, o.Outline.VersionNumber }).ToListAsync();
        foreach (var offering in offerings)
        {
            data.OfferingOutlineVersions[Key(offering.CourseCode, offering.SessionName)] = offering.VersionNumber;
        }

        // ? An offering is frozen once one of its course exams has locked its coverage scope
        var locked = await db.CourseExams.AsNoTracking()
            .Where(e => e.ScopeLockedAt != null)
            .Select(e => new { e.Offering.Course.CourseCode, e.Offering.Session.SessionName }).ToListAsync();
        foreach (var offering in locked)
        {
            data.LockedOfferings.Add(Key(offering.CourseCode, offering.SessionName));
        }

        var offeringSections = await db.OfferingSections.AsNoTracking()
            .Select(os => new
            {
                os.Offering.Course.CourseCode,
                os.Offering.Session.SessionName,
                os.Section.Program.ProgramCode,
                os.Section.SemesterNumber,
                os.Section.SectionName
            }).ToListAsync();
        foreach (var os in offeringSections)
        {
            data.OfferingSections.Add(Key(os.CourseCode, os.SessionName, os.ProgramCode, os.SemesterNumber.ToString(), os.SectionName));
        }

        // ? Only current assignments (ends_at IS NULL) count as existing, matching the publish procedure
        var teaching = await db.TeachingAssignments.AsNoTracking()
            .Where(t => t.EndsAt == null)
            .Select(t => new
            {
                t.OfferingSection.Offering.Course.CourseCode,
                t.OfferingSection.Offering.Session.SessionName,
                t.OfferingSection.Section.Program.ProgramCode,
                t.OfferingSection.Section.SemesterNumber,
                t.OfferingSection.Section.SectionName,
                t.TeacherUser.StaffNumber
            }).ToListAsync();
        foreach (var t in teaching)
        {
            data.OpenTeaching.Add(Key(t.CourseCode, t.SessionName, t.ProgramCode, t.SemesterNumber.ToString(), t.SectionName, t.StaffNumber));
        }

        var exams = await db.CourseExams.AsNoTracking()
            .Select(e => new { e.Offering.Course.CourseCode, e.Offering.Session.SessionName, e.ExamCycle.ExamType }).ToListAsync();
        foreach (var exam in exams)
        {
            data.CourseExams.Add(Key(exam.CourseCode, exam.SessionName, exam.ExamType));
        }

        List<string> roleCodes = await db.Roles.AsNoTracking().Select(r => r.RoleCode).ToListAsync();
        foreach (string code in roleCodes)
        {
            data.RoleCodes.Add(code);
        }

        var userRoles = await db.UserRoles.AsNoTracking()
            .Where(ur => ur.ValidUntil == null)
            .Select(ur => new
            {
                ur.User.StaffNumber,
                ur.Role.RoleCode,
                DepartmentCode = ur.Department == null ? "" : ur.Department.DepartmentCode
            }).ToListAsync();
        foreach (var userRole in userRoles)
        {
            data.OpenUserRoles.Add(Key(userRole.StaffNumber, userRole.RoleCode, userRole.DepartmentCode));
        }

        return data;
    }
}
