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

        IQueryable<VwCourseExam> query = _db.VwCourseExams.AsNoTracking().Where(e => e.SessionId == session);

        // ! Each role sees only its own scope
        if (actor.IsRole(RoleCodes.Hod) && actor.DepartmentId != null)
        {
            query = query.Where(e => e.LeadDepartmentId == actor.DepartmentId);
        }
        else if (actor.IsRole(RoleCodes.Teacher))
        {
            int teacherId = actor.UserId;
            query = query.Where(e => _db.VwRequiredCoverages.Any(r => r.CourseExamId == e.CourseExamId && r.TeacherUserId == teacherId));
        }

        List<VwCourseExam> exams = await query.OrderBy(e => e.CourseCode).ThenBy(e => e.ExamType).ToListAsync();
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

        bool codeUsed = await _db.Clos.AsNoTracking().AnyAsync(c => c.OutlineId == exam.OutlineId && c.CloCode == code);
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
        var clo = await _db.Clos.AsNoTracking().Where(c => c.CloId == cloId).Select(c => new { c.OutlineId }).FirstOrDefaultAsync();
        if (clo == null)
        {
            throw new ApiException(StatusCodes.Status404NotFound, ErrorCodes.NotFound, "CLO not found.");
        }

        // ! Only a current teacher of a course using this outline
        int teacherId = actor.UserId;
        bool teaches = await _db.VwCourseExams.AsNoTracking()
            .AnyAsync(e => e.OutlineId == clo.OutlineId && _db.VwRequiredCoverages.Any(r => r.CourseExamId == e.CourseExamId && r.TeacherUserId == teacherId));
        if (!teaches)
        {
            throw new ApiException(StatusCodes.Status403Forbidden, ErrorCodes.Forbidden, "Only a teacher of this course can change its CLOs.");
        }

        bool confirmed = await _db.ExamClos.AsNoTracking().AnyAsync(e => e.CloId == cloId);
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

        string? paperStatus = await _db.Papers.AsNoTracking()
            .Where(p => p.CourseExamId == examId && p.DeletedAt == null)
            .Select(p => p.WorkflowStatus)
            .FirstOrDefaultAsync();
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
        int matching = await _db.Clos.AsNoTracking().CountAsync(c => c.OutlineId == exam.OutlineId && ids.Contains(c.CloId));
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
        var offering = await _db.CourseOfferings.AsNoTracking()
            .Where(o => o.OfferingId == offeringId)
            .Select(o => new { o.LeadDepartmentId, o.SessionId, o.Session.SessionName, o.Course.CourseCode })
            .FirstOrDefaultAsync();
        if (offering == null)
        {
            throw new ApiException(StatusCodes.Status404NotFound, ErrorCodes.NotFound, "Course offering not found.");
        }

        RequireHodDepartment(actor, offering.LeadDepartmentId);

        int? cycleId = await _db.ExamCycles.AsNoTracking()
            .Where(c => c.SessionId == offering.SessionId && c.ExamType == request.ExamType)
            .Select(c => (int?)c.ExamCycleId)
            .FirstOrDefaultAsync();
        if (cycleId == null)
        {
            throw new ApiException(StatusCodes.Status409Conflict, ErrorCodes.Conflict,
                $"{offering.SessionName} has no {request.ExamType} exam cycle yet. Ask Data Cell to add it, then plan this exam.");
        }

        bool exists = await _db.CourseExams.AsNoTracking().AnyAsync(e => e.OfferingId == offeringId && e.ExamCycleId == cycleId);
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
        VwCourseExam exam = await _db.VwCourseExams.AsNoTracking().FirstAsync(e => e.CourseExamId == examId);
        return (await BuildSummariesAsync(new List<VwCourseExam> { exam }))[0];
    }

    // ---------- Data Cell ----------

    // * Add an exam cycle so the Final can be planned before its datesheet
    public async Task<ExamCycleResponse> AddExamCycleAsync(ActorContext actor, AddExamCycleRequest request)
    {
        string sessionName = request.SessionName.Trim();
        var session = await _db.AcademicSessions.AsNoTracking()
            .Where(s => s.SessionName == sessionName)
            .Select(s => new { s.SessionId, s.SessionName })
            .FirstOrDefaultAsync();
        if (session == null)
        {
            throw new ApiException(StatusCodes.Status404NotFound, ErrorCodes.NotFound, $"Session '{sessionName}' does not exist.");
        }

        bool exists = await _db.ExamCycles.AsNoTracking().AnyAsync(c => c.SessionId == session.SessionId && c.ExamType == request.ExamType);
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
        bool teaches = await _db.VwRequiredCoverages.AsNoTracking().AnyAsync(r => r.CourseExamId == examId && r.TeacherUserId == actor.UserId);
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
        VwCourseExam? exam = await _db.VwCourseExams.AsNoTracking().FirstOrDefaultAsync(e => e.CourseExamId == examId);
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
        var clos = await _db.Clos.AsNoTracking()
            .Where(c => c.OutlineId == exam.OutlineId)
            .OrderBy(c => c.CloCode)
            .Select(c => new { c.CloId, c.CloCode, c.CloStatement })
            .ToListAsync();
        var proposals = await _db.TeacherExamClos.AsNoTracking()
            .Where(p => p.CourseExamId == exam.CourseExamId)
            .Select(p => new { p.CloId, p.TeacherUserId, p.TeacherUser.FullName })
            .ToListAsync();
        HashSet<int> confirmed = (await _db.ExamClos.AsNoTracking()
            .Where(e => e.CourseExamId == exam.CourseExamId)
            .Select(e => e.CloId)
            .ToListAsync()).ToHashSet();

        List<ExamCloResponse> list = new List<ExamCloResponse>();
        foreach (var clo in clos)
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
        int? currentCycleId = await _db.SystemSettings.AsNoTracking().Select(s => s.ActiveExamCycleId).FirstOrDefaultAsync();
        Dictionary<int, string> departmentCodes = await _db.Departments.AsNoTracking().ToDictionaryAsync(d => d.DepartmentId, d => d.DepartmentCode);

        var papers = await _db.Papers.AsNoTracking()
            .Where(p => examIds.Contains(p.CourseExamId) && p.DeletedAt == null)
            .Select(p => new { p.PaperId, p.CourseExamId, p.WorkflowStatus })
            .ToListAsync();
        List<int> paperIds = papers.Select(p => p.PaperId).ToList();
        var setters = await _db.PaperAssignments.AsNoTracking()
            .Where(a => paperIds.Contains(a.PaperId) && a.EndedAt == null)
            .Select(a => new { a.PaperId, a.SetterUserId, a.SetterUser.FullName, a.AssignedAt, a.DueAt })
            .ToListAsync();
        var teacherCounts = await _db.VwRequiredCoverages.AsNoTracking()
            .Where(r => examIds.Contains(r.CourseExamId))
            .GroupBy(r => r.CourseExamId)
            .Select(g => new { CourseExamId = g.Key, Count = g.Select(r => r.TeacherUserId).Distinct().Count() })
            .ToListAsync();
        var confirmedCounts = await _db.ExamClos.AsNoTracking()
            .Where(e => examIds.Contains(e.CourseExamId))
            .GroupBy(e => e.CourseExamId)
            .Select(g => new { CourseExamId = g.Key, Count = g.Count() })
            .ToListAsync();
        var proposalCounts = await _db.TeacherExamClos.AsNoTracking()
            .Where(p => examIds.Contains(p.CourseExamId))
            .GroupBy(p => p.CourseExamId)
            .Select(g => new { CourseExamId = g.Key, Count = g.Select(p => p.TeacherUserId).Distinct().Count() })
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

            var paper = papers.FirstOrDefault(p => p.CourseExamId == exam.CourseExamId);
            if (paper != null)
            {
                summary.PaperId = paper.PaperId;
                summary.PaperStatus = paper.WorkflowStatus;
                var setter = setters.FirstOrDefault(s => s.PaperId == paper.PaperId);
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
        int? current = await _db.SystemSettings.AsNoTracking()
            .Where(s => s.ActiveExamCycleId != null)
            .Select(s => (int?)s.ActiveExamCycle!.SessionId)
            .FirstOrDefaultAsync();
        if (current != null)
        {
            return current;
        }

        return await _db.AcademicSessions.AsNoTracking().OrderByDescending(s => s.StartsOn).Select(s => (int?)s.SessionId).FirstOrDefaultAsync();
    }
}
