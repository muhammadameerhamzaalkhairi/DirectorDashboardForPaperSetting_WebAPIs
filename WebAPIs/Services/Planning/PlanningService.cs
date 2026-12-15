using System.Data;
using System.Data.Common;
using System.Globalization;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using WebAPIs.Data;
using WebAPIs.Errors;
using WebAPIs.Models;
using WebAPIs.Models.Auth;
using WebAPIs.Models.Planning;
using WebAPIs.Services.Auth;
using WebAPIs.Services.Common;

namespace WebAPIs.Services.Planning;

// * Midterm and Final planning: teacher CLO proposals, HOD setter assignment and CLO confirmation
// ? Writes go through the existing procedures (usp_ProposeExamCLOs, usp_AssignPaperSetter, usp_SetExamCLOs ...).
// ! The procedures check the roles a user holds; the API also requires the matching ACTIVE role and,
// ! for an HOD, that the course belongs to the active HOD role's department.
public class PlanningService
{
    // ? Paper states in which the setter can no longer be changed (same list as usp_AssignPaperSetter)
    private static readonly string[] LockedPaperStates = { "SUBMITTED", "HOD_REVIEWED", "APPROVED", "RECEIVED", "ARCHIVED" };

    private readonly BiitDbContext _db;
    private readonly AppTimeZone _timeZone;
    private readonly ILogger<PlanningService> _logger;

    public PlanningService(BiitDbContext db, AppTimeZone timeZone, ILogger<PlanningService> logger)
    {
        _db = db;
        _timeZone = timeZone;
        _logger = logger;
    }

    // ---------- Lists ----------

    // * Course exams the actor may see in a session (default: the current exam's session)
    public async Task<List<CourseExamSummaryResponse>> ListExamsAsync(ActorContext actor, int? sessionId)
    {
        int? session = sessionId ?? await GetDefaultSessionIdAsync();
        if (session == null)
        {
            return new List<CourseExamSummaryResponse>();
        }

        // ORIGINAL LINQ (kept for reference)
        // IQueryable<VwCourseExam> query = _db.VwCourseExams.AsNoTracking().Where(e => e.SessionId == session);
        //
        // // ! Each role sees only its own scope
        // if (actor.IsRole(RoleCodes.Hod) && actor.DepartmentId != null)
        // {
        //     query = query.Where(e => e.LeadDepartmentId == actor.DepartmentId);
        // }
        // else if (actor.IsRole(RoleCodes.Teacher))
        // {
        //     int teacherId = actor.UserId;
        //     query = query.Where(e => _db.VwRequiredCoverages.Any(r => r.CourseExamId == e.CourseExamId && r.TeacherUserId == teacherId));
        // }
        //
        // List<VwCourseExam> exams = await query.OrderBy(e => e.CourseCode).ThenBy(e => e.ExamType).ToListAsync();

        // ! Each role sees only its own scope: an HOD their department, a teacher the courses they teach
        bool onlyDepartment = actor.IsRole(RoleCodes.Hod) && actor.DepartmentId != null;
        bool onlyTaught = !onlyDepartment && actor.IsRole(RoleCodes.Teacher);
        List<VwCourseExam> exams = await _db.VwCourseExams
            .FromSqlInterpolated($@"
                SELECT
                    e.course_exam_id, e.offering_id, e.course_id, e.course_code, e.course_title,
                    e.session_id, e.session_name, e.exam_cycle_id, e.exam_type, e.lead_department_id,
                    e.outline_id, e.required_marks, e.duration_minutes, e.scope_locked_at
                FROM dbo.vw_CourseExam AS e
                WHERE e.session_id = {session}
                    AND ({onlyDepartment} = 0 OR e.lead_department_id = {actor.DepartmentId})
                    AND ({onlyTaught} = 0 OR EXISTS (
                        SELECT 1
                        FROM dbo.vw_RequiredCoverage AS r
                        WHERE r.course_exam_id = e.course_exam_id AND r.teacher_user_id = {actor.UserId}))
                ORDER BY e.course_code, e.exam_type")
            .AsNoTracking()
            .ToListAsync();
        return await BuildSummariesAsync(exams);
    }

    // ---------- Teacher ----------

    // * The course's CLOs with this teacher's proposal and the HOD's confirmed set
    public async Task<TeacherExamClosResponse> GetTeacherClosAsync(ActorContext actor, int examId)
    {
        VwCourseExam exam = await GetExamForTeacherAsync(actor, examId);
        TeacherExamClosResponse response = new TeacherExamClosResponse();
        response.Exam = (await BuildSummariesAsync(new List<VwCourseExam> { exam }))[0];
        response.OutlineId = exam.OutlineId;
        response.Clos = await BuildCloListAsync(exam, actor.UserId);
        return response;
    }

    // * Propose the CLOs this exam should assess (replaces the teacher's earlier proposal)
    public async Task<TeacherExamClosResponse> ProposeClosAsync(ActorContext actor, int examId, CloSelectionRequest request)
    {
        VwCourseExam exam = await GetExamForTeacherAsync(actor, examId);
        RefuseIfScopeLocked(exam);

        await StoredProcedure.ExecuteAsync(_db, "dbo.usp_ProposeExamCLOs",
            new SqlParameter("@ActorId", SqlDbType.Int) { Value = actor.UserId },
            new SqlParameter("@ExamId", SqlDbType.Int) { Value = examId },
            new SqlParameter("@Ids", SqlDbType.NVarChar, -1) { Value = JsonSerializer.Serialize(request.CloIds.Distinct()) });

        _logger.LogInformation("Teacher {UserId} proposed {Count} CLOs for course exam {ExamId}", actor.UserId, request.CloIds.Count, examId);
        return await GetTeacherClosAsync(actor, examId);
    }

    // * Teachers define the course's CLOs (added to the outline used by this exam)
    public async Task<TeacherExamClosResponse> AddCloAsync(ActorContext actor, int examId, CloRequest request)
    {
        VwCourseExam exam = await GetExamForTeacherAsync(actor, examId);
        string code = request.CloCode.Trim();

        // ORIGINAL LINQ (kept for reference)
        // bool codeUsed = await _db.Clos.AsNoTracking().AnyAsync(c => c.OutlineId == exam.OutlineId && c.CloCode == code);
        List<bool> codeRows = await _db.Database
            .SqlQuery<bool>($@"
                SELECT CAST(CASE WHEN EXISTS (
                    SELECT 1 FROM dbo.CLO WHERE outline_id = {exam.OutlineId} AND clo_code = {code}
                ) THEN 1 ELSE 0 END AS bit) AS Value")
            .ToListAsync();
        bool codeUsed = codeRows[0];
        if (codeUsed)
        {
            throw new ApiException(StatusCodes.Status409Conflict, ErrorCodes.Conflict, $"{exam.CourseCode} already has {code}. Use another code.");
        }

        await StoredProcedure.ExecuteForIdAsync(_db, "dbo.usp_AddOutlineCLO",
            new SqlParameter("@ActorId", SqlDbType.Int) { Value = actor.UserId },
            new SqlParameter("@OutlineId", SqlDbType.Int) { Value = exam.OutlineId },
            new SqlParameter("@Code", SqlDbType.NVarChar, 40) { Value = code },
            new SqlParameter("@Statement", SqlDbType.NVarChar, -1) { Value = request.CloStatement.Trim() });

        _logger.LogInformation("Teacher {UserId} added CLO {Code} to outline {OutlineId}", actor.UserId, code, exam.OutlineId);
        return await GetTeacherClosAsync(actor, examId);
    }

    // * Reword a CLO; wording an HOD has confirmed for an exam is frozen
    public async Task UpdateCloAsync(ActorContext actor, int cloId, CloRequest request)
    {
        // ORIGINAL LINQ (kept for reference)
        // var clo = await _db.Clos.AsNoTracking().Where(c => c.CloId == cloId).Select(c => new { c.OutlineId }).FirstOrDefaultAsync();
        List<CloOutlineRow> cloRows = await _db.Database
            .SqlQuery<CloOutlineRow>($@"SELECT TOP (1) outline_id AS OutlineId FROM dbo.CLO WHERE clo_id = {cloId}")
            .ToListAsync();
        CloOutlineRow? clo = cloRows.Count > 0 ? cloRows[0] : null;
        if (clo == null)
        {
            throw new ApiException(StatusCodes.Status404NotFound, ErrorCodes.NotFound, "CLO not found.");
        }

        // ! Only a current teacher of a course using this outline
        int teacherId = actor.UserId;
        // ORIGINAL LINQ (kept for reference)
        // bool teaches = await _db.VwCourseExams.AsNoTracking()
        //     .AnyAsync(e => e.OutlineId == clo.OutlineId && _db.VwRequiredCoverages.Any(r => r.CourseExamId == e.CourseExamId && r.TeacherUserId == teacherId));
        List<bool> teachesRows = await _db.Database
            .SqlQuery<bool>($@"
                SELECT CAST(CASE WHEN EXISTS (
                    SELECT 1 FROM dbo.vw_CourseExam AS e
                    WHERE e.outline_id = {clo.OutlineId}
                        AND EXISTS (SELECT 1 FROM dbo.vw_RequiredCoverage AS r
                            WHERE r.course_exam_id = e.course_exam_id AND r.teacher_user_id = {teacherId})
                ) THEN 1 ELSE 0 END AS bit) AS Value")
            .ToListAsync();
        bool teaches = teachesRows[0];
        if (!teaches)
        {
            throw new ApiException(StatusCodes.Status403Forbidden, ErrorCodes.Forbidden, "Only a teacher of this course can change its CLOs.");
        }

        // ORIGINAL LINQ (kept for reference)
        // bool confirmed = await _db.ExamClos.AsNoTracking().AnyAsync(e => e.CloId == cloId);
        List<bool> confirmedRows = await _db.Database
            .SqlQuery<bool>($@"
                SELECT CAST(CASE WHEN EXISTS (
                    SELECT 1 FROM dbo.EXAM_CLO WHERE clo_id = {cloId}
                ) THEN 1 ELSE 0 END AS bit) AS Value")
            .ToListAsync();
        bool confirmed = confirmedRows[0];
        if (confirmed)
        {
            throw new ApiException(StatusCodes.Status409Conflict, ErrorCodes.Conflict, "This CLO has been confirmed for an exam, so its wording is frozen. Define a new CLO instead.");
        }

        await StoredProcedure.ExecuteAsync(_db, "dbo.usp_UpdateOutlineCLO",
            new SqlParameter("@ActorId", SqlDbType.Int) { Value = actor.UserId },
            new SqlParameter("@CloId", SqlDbType.Int) { Value = cloId },
            new SqlParameter("@Code", SqlDbType.NVarChar, 40) { Value = request.CloCode.Trim() },
            new SqlParameter("@Statement", SqlDbType.NVarChar, -1) { Value = request.CloStatement.Trim() });
        _logger.LogInformation("Teacher {UserId} updated CLO {CloId}", actor.UserId, cloId);
    }

    // ---------- HOD ----------

    // * Setter choices (with the Section A default) and CLOs with proposals, for one course exam
    public async Task<ExamPlanningResponse> GetHodPlanningAsync(ActorContext actor, int examId)
    {
        VwCourseExam exam = await GetExamForHodAsync(actor, examId);

        ExamPlanningResponse response = new ExamPlanningResponse();
        response.Exam = (await BuildSummariesAsync(new List<VwCourseExam> { exam }))[0];
        response.SetterChoices = await GetSetterChoicesAsync(actor.UserId, examId);
        response.DefaultSetterUserId = response.SetterChoices.FirstOrDefault(choice => choice.IsDefault)?.TeacherUserId;
        response.Clos = await BuildCloListAsync(exam, null);
        return response;
    }

    // * Assign (or change) the paper setter
    public async Task<ExamPlanningResponse> AssignSetterAsync(ActorContext actor, int examId, int teacherUserId)
    {
        await GetExamForHodAsync(actor, examId);

        // ! Eligible setters are the course's current teachers
        List<SetterChoiceResponse> choices = await GetSetterChoicesAsync(actor.UserId, examId);
        if (!choices.Any(choice => choice.TeacherUserId == teacherUserId))
        {
            throw new ApiException(StatusCodes.Status400BadRequest, ErrorCodes.ValidationFailed, "Choose a setter from the teachers of this course.");
        }

        // ORIGINAL LINQ (kept for reference)
        // string? paperStatus = await _db.Papers.AsNoTracking()
        //     .Where(p => p.CourseExamId == examId && p.DeletedAt == null)
        //     .Select(p => p.WorkflowStatus)
        //     .FirstOrDefaultAsync();
        List<string> statusRows = await _db.Database
            .SqlQuery<string>($@"
                SELECT TOP (1) workflow_status AS Value
                FROM dbo.PAPER
                WHERE course_exam_id = {examId} AND deleted_at IS NULL")
            .ToListAsync();
        string? paperStatus = statusRows.Count > 0 ? statusRows[0] : null;
        if (paperStatus != null && LockedPaperStates.Contains(paperStatus))
        {
            throw new ApiException(StatusCodes.Status409Conflict, ErrorCodes.Conflict, $"The paper is {paperStatus.ToLowerInvariant().Replace('_', ' ')}, so its setter can no longer be changed.");
        }

        int paperId = await StoredProcedure.ExecuteForIdAsync(_db, "dbo.usp_AssignPaperSetter",
            new SqlParameter("@ActorId", SqlDbType.Int) { Value = actor.UserId },
            new SqlParameter("@ExamId", SqlDbType.Int) { Value = examId },
            new SqlParameter("@TeacherId", SqlDbType.Int) { Value = teacherUserId },
            new SqlParameter("@DueAt", SqlDbType.DateTime2) { Value = DBNull.Value });

        _logger.LogInformation("HOD {UserId} assigned teacher {TeacherId} to set paper {PaperId} (course exam {ExamId})", actor.UserId, teacherUserId, paperId, examId);
        return await GetHodPlanningAsync(actor, examId);
    }

    // * Confirm or adjust the CLOs this exam assesses
    public async Task<ExamPlanningResponse> ConfirmClosAsync(ActorContext actor, int examId, CloSelectionRequest request)
    {
        VwCourseExam exam = await GetExamForHodAsync(actor, examId);
        RefuseIfScopeLocked(exam);

        List<int> ids = request.CloIds.Distinct().ToList();
        // ORIGINAL LINQ (kept for reference)
        // int matching = await _db.Clos.AsNoTracking().CountAsync(c => c.OutlineId == exam.OutlineId && ids.Contains(c.CloId));
        // ? The ids go as one JSON parameter; OPENJSON turns it back into rows
        string idsJson = JsonSerializer.Serialize(ids);
        List<int> matchingRows = await _db.Database
            .SqlQuery<int>($@"
                SELECT COUNT(*) AS Value
                FROM dbo.CLO
                WHERE outline_id = {exam.OutlineId}
                    AND clo_id IN (SELECT CAST(value AS int) FROM OPENJSON({idsJson}))")
            .ToListAsync();
        int matching = matchingRows[0];
        if (matching != ids.Count)
        {
            throw new ApiException(StatusCodes.Status400BadRequest, ErrorCodes.ValidationFailed, $"Choose CLOs from the {exam.CourseCode} outline only.");
        }

        await StoredProcedure.ExecuteAsync(_db, "dbo.usp_SetExamCLOs",
            new SqlParameter("@ActorId", SqlDbType.Int) { Value = actor.UserId },
            new SqlParameter("@ExamId", SqlDbType.Int) { Value = examId },
            new SqlParameter("@CloIdsJson", SqlDbType.NVarChar, -1) { Value = JsonSerializer.Serialize(ids) });

        _logger.LogInformation("HOD {UserId} confirmed {Count} CLOs for course exam {ExamId}", actor.UserId, ids.Count, examId);
        return await GetHodPlanningAsync(actor, examId);
    }

    // * Plan an exam the workbook did not configure, usually the Final
    public async Task<CourseExamSummaryResponse> ConfigureCourseExamAsync(ActorContext actor, int offeringId, ConfigureCourseExamRequest request)
    {
        // ORIGINAL LINQ (kept for reference)
        // var offering = await _db.CourseOfferings.AsNoTracking()
        //     .Where(o => o.OfferingId == offeringId)
        //     .Select(o => new { o.LeadDepartmentId, o.SessionId, o.Session.SessionName, o.Course.CourseCode })
        //     .FirstOrDefaultAsync();
        List<PlannedOfferingRow> offeringRows = await _db.Database
            .SqlQuery<PlannedOfferingRow>($@"
                SELECT TOP (1)
                    o.lead_department_id AS LeadDepartmentId,
                    o.session_id AS SessionId,
                    s.session_name AS SessionName,
                    c.course_code AS CourseCode
                FROM dbo.COURSE_OFFERING AS o
                INNER JOIN dbo.ACADEMIC_SESSION AS s ON s.session_id = o.session_id
                INNER JOIN dbo.COURSE AS c ON c.course_id = o.course_id
                WHERE o.offering_id = {offeringId}")
            .ToListAsync();
        PlannedOfferingRow? offering = offeringRows.Count > 0 ? offeringRows[0] : null;
        if (offering == null)
        {
            throw new ApiException(StatusCodes.Status404NotFound, ErrorCodes.NotFound, "Course offering not found.");
        }

        RequireHodDepartment(actor, offering.LeadDepartmentId);

        // ORIGINAL LINQ (kept for reference)
        // int? cycleId = await _db.ExamCycles.AsNoTracking()
        //     .Where(c => c.SessionId == offering.SessionId && c.ExamType == request.ExamType)
        //     .Select(c => (int?)c.ExamCycleId)
        //     .FirstOrDefaultAsync();
        List<int> cycleIds = await _db.Database
            .SqlQuery<int>($@"
                SELECT TOP (1) exam_cycle_id AS Value
                FROM dbo.EXAM_CYCLE
                WHERE session_id = {offering.SessionId} AND exam_type = {request.ExamType}")
            .ToListAsync();
        int? cycleId = cycleIds.Count > 0 ? cycleIds[0] : null;
        if (cycleId == null)
        {
            throw new ApiException(StatusCodes.Status409Conflict, ErrorCodes.Conflict,
                $"{offering.SessionName} has no {request.ExamType} exam cycle yet. Ask Data Cell to add it, then plan this exam.");
        }

        // ORIGINAL LINQ (kept for reference)
        // bool exists = await _db.CourseExams.AsNoTracking().AnyAsync(e => e.OfferingId == offeringId && e.ExamCycleId == cycleId);
        List<bool> existsRows = await _db.Database
            .SqlQuery<bool>($@"
                SELECT CAST(CASE WHEN EXISTS (
                    SELECT 1 FROM dbo.COURSE_EXAM WHERE offering_id = {offeringId} AND exam_cycle_id = {cycleId}
                ) THEN 1 ELSE 0 END AS bit) AS Value")
            .ToListAsync();
        bool exists = existsRows[0];
        if (exists)
        {
            throw new ApiException(StatusCodes.Status409Conflict, ErrorCodes.Conflict, $"{offering.CourseCode} already has a {request.ExamType} exam in {offering.SessionName}.");
        }

        int examId = await StoredProcedure.ExecuteForIdAsync(_db, "dbo.usp_ConfigureCourseExam",
            new SqlParameter("@ActorId", SqlDbType.Int) { Value = actor.UserId },
            new SqlParameter("@OfferingId", SqlDbType.Int) { Value = offeringId },
            new SqlParameter("@ExamCycleId", SqlDbType.Int) { Value = cycleId.Value },
            new SqlParameter("@Marks", SqlDbType.Decimal) { Value = request.RequiredMarks, Precision = 10, Scale = 2 },
            new SqlParameter("@Duration", SqlDbType.Int) { Value = request.DurationMinutes });

        _logger.LogInformation("HOD {UserId} configured {ExamType} course exam {ExamId} for offering {OfferingId}", actor.UserId, request.ExamType, examId, offeringId);
        // ORIGINAL LINQ (kept for reference)
        // VwCourseExam exam = await _db.VwCourseExams.AsNoTracking().FirstAsync(e => e.CourseExamId == examId);
        List<VwCourseExam> newExamRows = await _db.VwCourseExams
            .FromSqlInterpolated($@"
                SELECT TOP (1)
                    course_exam_id, offering_id, course_id, course_code, course_title,
                    session_id, session_name, exam_cycle_id, exam_type, lead_department_id,
                    outline_id, required_marks, duration_minutes, scope_locked_at
                FROM dbo.vw_CourseExam
                WHERE course_exam_id = {examId}")
            .AsNoTracking()
            .ToListAsync();
        VwCourseExam exam = newExamRows.First();
        return (await BuildSummariesAsync(new List<VwCourseExam> { exam }))[0];
    }

    // ---------- Data Cell ----------

    // * Add an exam cycle so the Final can be planned before its datesheet
    public async Task<ExamCycleResponse> AddExamCycleAsync(ActorContext actor, AddExamCycleRequest request)
    {
        string sessionName = request.SessionName.Trim();
        // ORIGINAL LINQ (kept for reference)
        // var session = await _db.AcademicSessions.AsNoTracking()
        //     .Where(s => s.SessionName == sessionName)
        //     .Select(s => new { s.SessionId, s.SessionName })
        //     .FirstOrDefaultAsync();
        List<NamedSessionRow> sessionRows = await _db.Database
            .SqlQuery<NamedSessionRow>($@"
                SELECT TOP (1) session_id AS SessionId, session_name AS SessionName
                FROM dbo.ACADEMIC_SESSION
                WHERE session_name = {sessionName}")
            .ToListAsync();
        NamedSessionRow? session = sessionRows.Count > 0 ? sessionRows[0] : null;
        if (session == null)
        {
            throw new ApiException(StatusCodes.Status404NotFound, ErrorCodes.NotFound, $"Session '{sessionName}' does not exist.");
        }

        // ORIGINAL LINQ (kept for reference)
        // bool exists = await _db.ExamCycles.AsNoTracking().AnyAsync(c => c.SessionId == session.SessionId && c.ExamType == request.ExamType);
        List<bool> existsRows = await _db.Database
            .SqlQuery<bool>($@"
                SELECT CAST(CASE WHEN EXISTS (
                    SELECT 1 FROM dbo.EXAM_CYCLE WHERE session_id = {session.SessionId} AND exam_type = {request.ExamType}
                ) THEN 1 ELSE 0 END AS bit) AS Value")
            .ToListAsync();
        bool exists = existsRows[0];
        if (exists)
        {
            throw new ApiException(StatusCodes.Status409Conflict, ErrorCodes.Conflict, $"{session.SessionName} already has a {request.ExamType} exam cycle.");
        }

        int cycleId = await StoredProcedure.ExecuteForIdAsync(_db, "dbo.usp_AddExamCycle",
            new SqlParameter("@ActorId", SqlDbType.Int) { Value = actor.UserId },
            new SqlParameter("@session_id", SqlDbType.Int) { Value = session.SessionId },
            new SqlParameter("@exam_type", SqlDbType.NVarChar, 40) { Value = request.ExamType });

        _logger.LogInformation("User {UserId} added {ExamType} exam cycle {CycleId} for {Session}", actor.UserId, request.ExamType, cycleId, session.SessionName);
        return new ExamCycleResponse { ExamCycleId = cycleId, SessionName = session.SessionName, ExamType = request.ExamType };
    }

    // ---------- Access checks ----------

    // ! The teacher must currently teach a section of this course
    private async Task<VwCourseExam> GetExamForTeacherAsync(ActorContext actor, int examId)
    {
        VwCourseExam exam = await FindExamAsync(examId);
        // ORIGINAL LINQ (kept for reference)
        // bool teaches = await _db.VwRequiredCoverages.AsNoTracking().AnyAsync(r => r.CourseExamId == examId && r.TeacherUserId == actor.UserId);
        List<bool> teachesRows = await _db.Database
            .SqlQuery<bool>($@"
                SELECT CAST(CASE WHEN EXISTS (
                    SELECT 1 FROM dbo.vw_RequiredCoverage
                    WHERE course_exam_id = {examId} AND teacher_user_id = {actor.UserId}
                ) THEN 1 ELSE 0 END AS bit) AS Value")
            .ToListAsync();
        bool teaches = teachesRows[0];
        if (!teaches)
        {
            throw new ApiException(StatusCodes.Status403Forbidden, ErrorCodes.Forbidden, $"You do not teach {exam.CourseCode}.");
        }

        return exam;
    }

    // ! An HOD plans only courses led by their active role's department
    private async Task<VwCourseExam> GetExamForHodAsync(ActorContext actor, int examId)
    {
        VwCourseExam exam = await FindExamAsync(examId);
        RequireHodDepartment(actor, exam.LeadDepartmentId);
        return exam;
    }

    private static void RequireHodDepartment(ActorContext actor, int leadDepartmentId)
    {
        // ? An HOD role without a department covers every department (same rule as usp_RequireRole)
        if (actor.DepartmentId != null && actor.DepartmentId != leadDepartmentId)
        {
            throw new ApiException(StatusCodes.Status403Forbidden, ErrorCodes.Forbidden, "This course is led by another department.");
        }
    }

    private async Task<VwCourseExam> FindExamAsync(int examId)
    {
        // ORIGINAL LINQ (kept for reference)
        // VwCourseExam? exam = await _db.VwCourseExams.AsNoTracking().FirstOrDefaultAsync(e => e.CourseExamId == examId);
        List<VwCourseExam> examRows = await _db.VwCourseExams
            .FromSqlInterpolated($@"
                SELECT TOP (1)
                    course_exam_id, offering_id, course_id, course_code, course_title,
                    session_id, session_name, exam_cycle_id, exam_type, lead_department_id,
                    outline_id, required_marks, duration_minutes, scope_locked_at
                FROM dbo.vw_CourseExam
                WHERE course_exam_id = {examId}")
            .AsNoTracking()
            .ToListAsync();
        VwCourseExam? exam = examRows.Count > 0 ? examRows[0] : null;
        if (exam == null)
        {
            throw new ApiException(StatusCodes.Status404NotFound, ErrorCodes.NotFound, "Course exam not found.");
        }

        return exam;
    }

    private static void RefuseIfScopeLocked(VwCourseExam exam)
    {
        if (exam.ScopeLockedAt != null)
        {
            throw new ApiException(StatusCodes.Status409Conflict, ErrorCodes.Conflict, "Drafting has started, so this exam's CLOs can no longer change.");
        }
    }

    // ---------- Builders ----------

    // * dbo.usp_GetSetterChoices: the course's teachers, with the Section A teacher as default when clear
    private async Task<List<SetterChoiceResponse>> GetSetterChoicesAsync(int actorId, int examId)
    {
        Dictionary<int, SetterChoiceResponse> choices = new Dictionary<int, SetterChoiceResponse>();
        DbConnection connection = _db.Database.GetDbConnection();
        await _db.Database.OpenConnectionAsync();
        try
        {
            using DbCommand command = connection.CreateCommand();
            command.CommandText = "dbo.usp_GetSetterChoices";
            command.CommandType = CommandType.StoredProcedure;
            command.Parameters.Add(new SqlParameter("@ActorId", SqlDbType.Int) { Value = actorId });
            command.Parameters.Add(new SqlParameter("@ExamId", SqlDbType.Int) { Value = examId });

            // ? First result: teacher_user_id, full_name, section_name, is_default (one row per section)
            using DbDataReader reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                int teacherId = reader.GetInt32(0);
                if (!choices.TryGetValue(teacherId, out SetterChoiceResponse? choice))
                {
                    choice = new SetterChoiceResponse { TeacherUserId = teacherId, FullName = reader.GetString(1) };
                    choices[teacherId] = choice;
                }

                choice.Sections.Add(reader.GetString(2));
                choice.IsDefault = choice.IsDefault || reader.GetBoolean(3);
            }
        }
        finally
        {
            await _db.Database.CloseConnectionAsync();
        }

        return choices.Values.OrderBy(choice => choice.Sections.Min()).ToList();
    }

    // * CLOs of the exam's outline with proposals and confirmation
    private async Task<List<ExamCloResponse>> BuildCloListAsync(VwCourseExam exam, int? currentTeacherId)
    {
        // ORIGINAL LINQ (kept for reference)
        // var clos = await _db.Clos.AsNoTracking()
        //     .Where(c => c.OutlineId == exam.OutlineId)
        //     .OrderBy(c => c.CloCode)
        //     .Select(c => new { c.CloId, c.CloCode, c.CloStatement })
        //     .ToListAsync();
        // var proposals = await _db.TeacherExamClos.AsNoTracking()
        //     .Where(p => p.CourseExamId == exam.CourseExamId)
        //     .Select(p => new { p.CloId, p.TeacherUserId, p.TeacherUser.FullName })
        //     .ToListAsync();
        // HashSet<int> confirmed = (await _db.ExamClos.AsNoTracking()
        //     .Where(e => e.CourseExamId == exam.CourseExamId)
        //     .Select(e => e.CloId)
        //     .ToListAsync()).ToHashSet();
        List<CloRow> clos = await _db.Database
            .SqlQuery<CloRow>($@"
                SELECT clo_id AS CloId, clo_code AS CloCode, clo_statement AS CloStatement
                FROM dbo.CLO
                WHERE outline_id = {exam.OutlineId}
                ORDER BY clo_code")
            .ToListAsync();
        List<ProposalRow> proposals = await _db.Database
            .SqlQuery<ProposalRow>($@"
                SELECT p.clo_id AS CloId, p.teacher_user_id AS TeacherUserId, u.full_name AS FullName
                FROM dbo.TEACHER_EXAM_CLO AS p
                INNER JOIN dbo.APP_USER AS u ON u.user_id = p.teacher_user_id
                WHERE p.course_exam_id = {exam.CourseExamId}")
            .ToListAsync();
        List<int> confirmedIds = await _db.Database
            .SqlQuery<int>($@"
                SELECT clo_id AS Value
                FROM dbo.EXAM_CLO
                WHERE course_exam_id = {exam.CourseExamId}")
            .ToListAsync();
        HashSet<int> confirmed = new HashSet<int>(confirmedIds);


        List<ExamCloResponse> list = new List<ExamCloResponse>();
        foreach (CloRow clo in clos)
        {
            ExamCloResponse item = new ExamCloResponse();
            item.CloId = clo.CloId;
            item.CloCode = clo.CloCode;
            item.CloStatement = clo.CloStatement;
            item.ProposedBy = proposals.Where(p => p.CloId == clo.CloId).Select(p => p.FullName).OrderBy(name => name).ToList();
            item.ProposedByMe = currentTeacherId != null && proposals.Any(p => p.CloId == clo.CloId && p.TeacherUserId == currentTeacherId);
            item.Confirmed = confirmed.Contains(clo.CloId);

            // ? Preselect the confirmed set; before any confirmation, preselect what teachers proposed
            item.Preselected = confirmed.Count > 0 ? item.Confirmed : item.ProposedBy.Count > 0;
            list.Add(item);
        }

        return list;
    }

    private async Task<List<CourseExamSummaryResponse>> BuildSummariesAsync(List<VwCourseExam> exams)
    {
        List<int> examIds = exams.Select(e => e.CourseExamId).ToList();
        // ORIGINAL LINQ (kept for reference)
        // int? currentCycleId = await _db.SystemSettings.AsNoTracking().Select(s => s.ActiveExamCycleId).FirstOrDefaultAsync();
        // Dictionary<int, string> departmentCodes = await _db.Departments.AsNoTracking().ToDictionaryAsync(d => d.DepartmentId, d => d.DepartmentCode);
        //
        // var papers = await _db.Papers.AsNoTracking()
        //     .Where(p => examIds.Contains(p.CourseExamId) && p.DeletedAt == null)
        //     .Select(p => new { p.PaperId, p.CourseExamId, p.WorkflowStatus })
        //     .ToListAsync();
        // List<int> paperIds = papers.Select(p => p.PaperId).ToList();
        // var setters = await _db.PaperAssignments.AsNoTracking()
        //     .Where(a => paperIds.Contains(a.PaperId) && a.EndedAt == null)
        //     .Select(a => new { a.PaperId, a.SetterUserId, a.SetterUser.FullName, a.AssignedAt, a.DueAt })
        //     .ToListAsync();
        // var teacherCounts = await _db.VwRequiredCoverages.AsNoTracking()
        //     .Where(r => examIds.Contains(r.CourseExamId))
        //     .GroupBy(r => r.CourseExamId)
        //     .Select(g => new { CourseExamId = g.Key, Count = g.Select(r => r.TeacherUserId).Distinct().Count() })
        //     .ToListAsync();
        // var confirmedCounts = await _db.ExamClos.AsNoTracking()
        //     .Where(e => examIds.Contains(e.CourseExamId))
        //     .GroupBy(e => e.CourseExamId)
        //     .Select(g => new { CourseExamId = g.Key, Count = g.Count() })
        //     .ToListAsync();
        // var proposalCounts = await _db.TeacherExamClos.AsNoTracking()
        //     .Where(p => examIds.Contains(p.CourseExamId))
        //     .GroupBy(p => p.CourseExamId)
        //     .Select(g => new { CourseExamId = g.Key, Count = g.Select(p => p.TeacherUserId).Distinct().Count() })
        //     .ToListAsync();
        // * The id lists are passed as one JSON parameter and read back with OPENJSON
        string examIdsJson = JsonSerializer.Serialize(examIds);

        List<int?> cycleRows = await _db.Database
            .SqlQuery<int?>($@"SELECT TOP (1) active_exam_cycle_id AS Value FROM dbo.SYSTEM_SETTINGS")
            .ToListAsync();
        int? currentCycleId = cycleRows.Count > 0 ? cycleRows[0] : null;

        List<DepartmentRow> departmentRows = await _db.Database
            .SqlQuery<DepartmentRow>($@"
                SELECT department_id AS DepartmentId, department_code AS DepartmentCode
                FROM dbo.DEPARTMENT")
            .ToListAsync();
        Dictionary<int, string> departmentCodes = new Dictionary<int, string>();
        foreach (DepartmentRow department in departmentRows)
        {
            departmentCodes.Add(department.DepartmentId, department.DepartmentCode);
        }

        List<PaperRow> papers = await _db.Database
            .SqlQuery<PaperRow>($@"
                SELECT paper_id AS PaperId, course_exam_id AS CourseExamId, workflow_status AS WorkflowStatus
                FROM dbo.PAPER
                WHERE course_exam_id IN (SELECT CAST(value AS int) FROM OPENJSON({examIdsJson}))
                    AND deleted_at IS NULL")
            .ToListAsync();

        List<int> paperIds = papers.Select(p => p.PaperId).ToList();
        string paperIdsJson = JsonSerializer.Serialize(paperIds);
        List<SetterRow> setters = await _db.Database
            .SqlQuery<SetterRow>($@"
                SELECT
                    a.paper_id AS PaperId,
                    a.setter_user_id AS SetterUserId,
                    u.full_name AS FullName,
                    a.assigned_at AS AssignedAt,
                    a.due_at AS DueAt
                FROM dbo.PAPER_ASSIGNMENT AS a
                INNER JOIN dbo.APP_USER AS u ON u.user_id = a.setter_user_id
                WHERE a.paper_id IN (SELECT CAST(value AS int) FROM OPENJSON({paperIdsJson}))
                    AND a.ended_at IS NULL")
            .ToListAsync();

        List<ExamCountRow> teacherCounts = await _db.Database
            .SqlQuery<ExamCountRow>($@"
                SELECT course_exam_id AS CourseExamId, COUNT(DISTINCT teacher_user_id) AS [Count]
                FROM dbo.vw_RequiredCoverage
                WHERE course_exam_id IN (SELECT CAST(value AS int) FROM OPENJSON({examIdsJson}))
                GROUP BY course_exam_id")
            .ToListAsync();
        List<ExamCountRow> confirmedCounts = await _db.Database
            .SqlQuery<ExamCountRow>($@"
                SELECT course_exam_id AS CourseExamId, COUNT(*) AS [Count]
                FROM dbo.EXAM_CLO
                WHERE course_exam_id IN (SELECT CAST(value AS int) FROM OPENJSON({examIdsJson}))
                GROUP BY course_exam_id")
            .ToListAsync();
        List<ExamCountRow> proposalCounts = await _db.Database
            .SqlQuery<ExamCountRow>($@"
                SELECT course_exam_id AS CourseExamId, COUNT(DISTINCT teacher_user_id) AS [Count]
                FROM dbo.TEACHER_EXAM_CLO
                WHERE course_exam_id IN (SELECT CAST(value AS int) FROM OPENJSON({examIdsJson}))
                GROUP BY course_exam_id")
            .ToListAsync();


        List<CourseExamSummaryResponse> summaries = new List<CourseExamSummaryResponse>();
        foreach (VwCourseExam exam in exams)
        {
            CourseExamSummaryResponse summary = new CourseExamSummaryResponse();
            summary.CourseExamId = exam.CourseExamId;
            summary.OfferingId = exam.OfferingId;
            summary.CourseCode = exam.CourseCode;
            summary.CourseTitle = exam.CourseTitle;
            summary.SessionName = exam.SessionName;
            summary.ExamCycleId = exam.ExamCycleId;
            summary.ExamType = exam.ExamType;
            summary.LeadDepartmentCode = departmentCodes.TryGetValue(exam.LeadDepartmentId, out string? code) ? code : "";
            summary.RequiredMarks = exam.RequiredMarks;
            summary.DurationMinutes = exam.DurationMinutes;
            summary.ScopeLocked = exam.ScopeLockedAt != null;
            summary.IsCurrentExam = currentCycleId == exam.ExamCycleId;
            summary.TeacherCount = teacherCounts.FirstOrDefault(t => t.CourseExamId == exam.CourseExamId)?.Count ?? 0;
            summary.ConfirmedCloCount = confirmedCounts.FirstOrDefault(c => c.CourseExamId == exam.CourseExamId)?.Count ?? 0;
            summary.ProposalCount = proposalCounts.FirstOrDefault(p => p.CourseExamId == exam.CourseExamId)?.Count ?? 0;

            PaperRow? paper = papers.FirstOrDefault(p => p.CourseExamId == exam.CourseExamId);
            if (paper != null)
            {
                summary.PaperId = paper.PaperId;
                summary.PaperStatus = paper.WorkflowStatus;
                SetterRow? setter = setters.FirstOrDefault(s => s.PaperId == paper.PaperId);
                if (setter != null)
                {
                    summary.Setter = new SetterResponse
                    {
                        UserId = setter.SetterUserId,
                        FullName = setter.FullName,
                        AssignedAtUtc = DateTime.SpecifyKind(setter.AssignedAt, DateTimeKind.Utc),
                        DueAtUtc = setter.DueAt == null ? null : DateTime.SpecifyKind(setter.DueAt.Value, DateTimeKind.Utc),
                        DueAtLocal = setter.DueAt == null ? null : _timeZone.FromUtc(setter.DueAt.Value).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)
                    };
                }
            }

            summaries.Add(summary);
        }

        return summaries;
    }

    private async Task<int?> GetDefaultSessionIdAsync()
    {
        // ? The current exam's session, otherwise the latest session
        // ORIGINAL LINQ (kept for reference)
        // int? current = await _db.SystemSettings.AsNoTracking()
        //     .Where(s => s.ActiveExamCycleId != null)
        //     .Select(s => (int?)s.ActiveExamCycle!.SessionId)
        //     .FirstOrDefaultAsync();
        List<int> currentRows = await _db.Database
            .SqlQuery<int>($@"
                SELECT TOP (1) c.session_id AS Value
                FROM dbo.SYSTEM_SETTINGS AS s
                INNER JOIN dbo.EXAM_CYCLE AS c ON c.exam_cycle_id = s.active_exam_cycle_id
                WHERE s.active_exam_cycle_id IS NOT NULL")
            .ToListAsync();
        int? current = null;
        if (currentRows.Count > 0)
        {
            current = currentRows[0];
        }

        if (current != null)
        {
            return current;
        }

        // ORIGINAL LINQ (kept for reference)
        // return await _db.AcademicSessions.AsNoTracking().OrderByDescending(s => s.StartsOn).Select(s => (int?)s.SessionId).FirstOrDefaultAsync();
        List<int> latestRows = await _db.Database
            .SqlQuery<int>($@"SELECT TOP (1) session_id AS Value FROM dbo.ACADEMIC_SESSION ORDER BY starts_on DESC")
            .ToListAsync();
        if (latestRows.Count == 0)
        {
            return null;
        }

        return latestRows[0];
    }

    // * Small row types for the raw SQL above
    private class CloRow
    {
        public int CloId { get; set; }

        public string CloCode { get; set; } = null!;

        public string CloStatement { get; set; } = null!;
    }

    private class ProposalRow
    {
        public int CloId { get; set; }

        public int TeacherUserId { get; set; }

        public string FullName { get; set; } = null!;
    }

    private class DepartmentRow
    {
        public int DepartmentId { get; set; }

        public string DepartmentCode { get; set; } = null!;
    }

    private class PaperRow
    {
        public int PaperId { get; set; }

        public int CourseExamId { get; set; }

        public string WorkflowStatus { get; set; } = null!;
    }

    private class SetterRow
    {
        public int PaperId { get; set; }

        public int SetterUserId { get; set; }

        public string FullName { get; set; } = null!;

        public DateTime AssignedAt { get; set; }

        public DateTime? DueAt { get; set; }
    }

    private class ExamCountRow
    {
        public int CourseExamId { get; set; }

        public int Count { get; set; }
    }

    // * The outline a CLO belongs to
    private class CloOutlineRow
    {
        public int OutlineId { get; set; }
    }

    // * The offering an exam is being planned for
    private class PlannedOfferingRow
    {
        public int LeadDepartmentId { get; set; }

        public int SessionId { get; set; }

        public string SessionName { get; set; } = null!;

        public string CourseCode { get; set; } = null!;
    }

    // * A session found by its name
    private class NamedSessionRow
    {
        public int SessionId { get; set; }

        public string SessionName { get; set; } = null!;
    }
}
