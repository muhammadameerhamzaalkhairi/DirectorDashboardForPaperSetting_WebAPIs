using System.Data;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using WebAPIs.Data;
using WebAPIs.Errors;
using WebAPIs.Models;
using WebAPIs.Models.Auth;
using WebAPIs.Models.Coverage;
using WebAPIs.Services.Auth;
using WebAPIs.Services.Common;

namespace WebAPIs.Services.Coverage;

// * Section coverage, common topics and the drafting gate
// ? Rules come from the database:
// ?   - usp_SaveCoverage stores one section's topics (DRAFT or SUBMITTED)
// ?   - vw_ComputedCommonTopic: a topic is common only when every section has a teacher, every teacher
// ?     has SUBMITTED coverage, and every one marked that topic COVERED
// ?   - usp_StartPaperRevision refuses to start drafting until CLOs are confirmed and a common topic exists,
// ?     then locks the common topics and the exam scope
public class CoverageService
{
    private static readonly string[] DraftableStates = { "ASSIGNED", "DRAFT", "CHANGES_REQUESTED" };

    private readonly BiitDbContext _db;
    private readonly ILogger<CoverageService> _logger;

    public CoverageService(BiitDbContext db, ILogger<CoverageService> logger)
    {
        _db = db;
        _logger = logger;
    }

    // ---------- Teacher ----------

    public async Task<TeacherCoverageResponse> GetTeacherCoverageAsync(ActorContext actor, int examId)
    {
        VwCourseExam exam = await FindExamAsync(examId);
        List<VwRequiredCoverage> mySections = await GetMySectionsAsync(actor.UserId, examId);
        if (mySections.Count == 0)
        {
            throw new ApiException(StatusCodes.Status403Forbidden, ErrorCodes.Forbidden, $"You do not teach {exam.CourseCode}.");
        }

        TeacherCoverageResponse response = new TeacherCoverageResponse();
        response.CourseExamId = exam.CourseExamId;
        response.CourseCode = exam.CourseCode;
        response.ExamType = exam.ExamType;
        response.ScopeLocked = exam.ScopeLockedAt != null;
        response.Topics = await GetOutlineTopicsAsync(exam.OutlineId);

        List<int> assignmentIds = mySections.Select(s => s.TeachingAssignmentId).ToList();
        var coverage = await _db.TopicCoverages.AsNoTracking()
            .Where(c => c.CourseExamId == examId && assignmentIds.Contains(c.TeachingAssignmentId))
            .Select(c => new { c.TeachingAssignmentId, c.TopicId, c.CoverageStatus })
            .ToListAsync();

        foreach (VwRequiredCoverage section in mySections.OrderBy(s => s.SectionName))
        {
            MySectionCoverageResponse item = new MySectionCoverageResponse();
            item.TeachingAssignmentId = section.TeachingAssignmentId;
            item.SectionName = section.SectionName;
            item.SubmissionStatus = section.SubmissionStatus ?? "DRAFT";
            item.SubmittedAtUtc = AsUtc(section.SubmittedAt);
            item.Topics = coverage
                .Where(c => c.TeachingAssignmentId == section.TeachingAssignmentId)
                .Select(c => new TopicStatusItem { TopicId = c.TopicId, Status = c.CoverageStatus })
                .ToList();
            response.MySections.Add(item);
        }

        return response;
    }

    // * Save (or submit) the coverage of one of the teacher's sections
    public async Task<TeacherCoverageResponse> SaveCoverageAsync(ActorContext actor, int examId, int teachingAssignmentId, SaveCoverageRequest request)
    {
        VwCourseExam exam = await FindExamAsync(examId);

        // ! Teachers record coverage only for their own sections of this course
        List<VwRequiredCoverage> mySections = await GetMySectionsAsync(actor.UserId, examId);
        if (!mySections.Any(s => s.TeachingAssignmentId == teachingAssignmentId))
        {
            throw new ApiException(StatusCodes.Status403Forbidden, ErrorCodes.Forbidden, "This section is not assigned to you.");
        }

        if (exam.ScopeLockedAt != null)
        {
            throw new ApiException(StatusCodes.Status409Conflict, ErrorCodes.Conflict, "Drafting has started, so coverage for this exam is locked.");
        }

        // * Each topic once, and only topics of this course's outline
        List<int> topicIds = request.Topics.Select(t => t.TopicId).ToList();
        if (topicIds.Count != topicIds.Distinct().Count())
        {
            throw new ApiException(StatusCodes.Status400BadRequest, ErrorCodes.ValidationFailed, "Each topic may appear only once.");
        }

        int matching = await _db.Topics.AsNoTracking().CountAsync(t => t.OutlineId == exam.OutlineId && topicIds.Contains(t.TopicId));
        if (matching != topicIds.Count)
        {
            throw new ApiException(StatusCodes.Status400BadRequest, ErrorCodes.ValidationFailed, $"Choose topics from the {exam.CourseCode} outline only.");
        }

        string topicsJson = JsonSerializer.Serialize(request.Topics.Select(t => new { topic_id = t.TopicId, status = t.Status }));
        await StoredProcedure.ExecuteAsync(_db, "dbo.usp_SaveCoverage",
            new SqlParameter("@ActorId", SqlDbType.Int) { Value = actor.UserId },
            new SqlParameter("@ExamId", SqlDbType.Int) { Value = examId },
            new SqlParameter("@TeachingAssignmentId", SqlDbType.Int) { Value = teachingAssignmentId },
            new SqlParameter("@TopicsJson", SqlDbType.NVarChar, -1) { Value = topicsJson },
            new SqlParameter("@Submit", SqlDbType.Bit) { Value = request.Submit });

        _logger.LogInformation("Teacher {UserId} {Action} coverage for teaching assignment {AssignmentId} (course exam {ExamId}, {Count} topics)",
            actor.UserId, request.Submit ? "submitted" : "saved", teachingAssignmentId, examId, request.Topics.Count);
        return await GetTeacherCoverageAsync(actor, examId);
    }

    // ---------- Matrix and readiness ----------

    // * Every section's coverage and the common topics (teachers of the course, the department's HOD, Director, Data Cell)
    public async Task<CoverageMatrixResponse> GetMatrixAsync(ActorContext actor, int examId)
    {
        VwCourseExam exam = await FindExamAsync(examId);
        await RequireViewAccessAsync(actor, exam);

        List<VwRequiredCoverage> required = await _db.VwRequiredCoverages.AsNoTracking()
            .Where(r => r.CourseExamId == examId)
            .OrderBy(r => r.SectionName).ThenBy(r => r.FullName)
            .ToListAsync();
        List<OutlineTopicResponse> topics = await GetOutlineTopicsAsync(exam.OutlineId);
        var coverage = await _db.TopicCoverages.AsNoTracking()
            .Where(c => c.CourseExamId == examId)
            .Select(c => new { c.TeachingAssignmentId, c.TopicId, c.CoverageStatus })
            .ToListAsync();

        CoverageMatrixResponse response = new CoverageMatrixResponse();
        response.CourseExamId = exam.CourseExamId;
        response.CourseCode = exam.CourseCode;
        response.CourseTitle = exam.CourseTitle;
        response.ExamType = exam.ExamType;
        response.ScopeLocked = exam.ScopeLockedAt != null;
        response.SectionsWithoutTeacher = await GetSectionsWithoutTeacherAsync(exam);

        foreach (VwRequiredCoverage section in required)
        {
            response.Sections.Add(new SectionCoverageResponse
            {
                TeachingAssignmentId = section.TeachingAssignmentId,
                SectionName = section.SectionName,
                TeacherUserId = section.TeacherUserId,
                TeacherName = section.FullName,
                SubmissionStatus = section.SubmissionStatus ?? "DRAFT",
                SubmittedAtUtc = AsUtc(section.SubmittedAt)
            });
        }

        response.CommonTopicsLocked = exam.ScopeLockedAt != null;
        response.CommonTopics = await GetCommonTopicsAsync(exam, topics);
        HashSet<int> commonIds = response.CommonTopics.Select(t => t.TopicId).ToHashSet();

        foreach (OutlineTopicResponse topic in topics)
        {
            TopicCoverageRowResponse row = new TopicCoverageRowResponse();
            row.TopicId = topic.TopicId;
            row.TopicTitle = topic.TopicTitle;
            row.ParentTopicId = topic.ParentTopicId;
            row.IsCommon = commonIds.Contains(topic.TopicId);
            foreach (VwRequiredCoverage section in required)
            {
                var entry = coverage.FirstOrDefault(c => c.TeachingAssignmentId == section.TeachingAssignmentId && c.TopicId == topic.TopicId);
                row.StatusBySection[section.TeachingAssignmentId] = entry?.CoverageStatus ?? CoverageStatus.NotStarted;
            }

            response.Topics.Add(row);
        }

        response.Readiness = await GetReadinessAsync(exam);
        return response;
    }

    // * What still blocks drafting for this exam (empty Reasons means drafting can start)
    public async Task<DraftingReadinessResponse> GetReadinessAsync(VwCourseExam exam)
    {
        DraftingReadinessResponse readiness = new DraftingReadinessResponse();

        int? currentCycle = await _db.SystemSettings.AsNoTracking().Select(s => s.ActiveExamCycleId).FirstOrDefaultAsync();
        readiness.IsCurrentExam = currentCycle == exam.ExamCycleId;
        if (!readiness.IsCurrentExam)
        {
            readiness.Reasons.Add($"Drafting opens when Data Cell confirms the {exam.SessionName} {exam.ExamType} datesheet as the current exam.");
        }

        var paper = await _db.Papers.AsNoTracking()
            .Where(p => p.CourseExamId == exam.CourseExamId && p.DeletedAt == null)
            .Select(p => new { p.PaperId, p.WorkflowStatus })
            .FirstOrDefaultAsync();
        readiness.SetterAssigned = paper != null && await _db.PaperAssignments.AsNoTracking().AnyAsync(a => a.PaperId == paper.PaperId && a.EndedAt == null);
        if (!readiness.SetterAssigned)
        {
            readiness.Reasons.Add("The HOD has not assigned a setter.");
        }
        else if (!DraftableStates.Contains(paper!.WorkflowStatus))
        {
            readiness.Reasons.Add($"The paper is {paper.WorkflowStatus.ToLowerInvariant().Replace('_', ' ')}, so a draft cannot be started.");
        }

        readiness.ClosConfirmed = await _db.ExamClos.AsNoTracking().AnyAsync(e => e.CourseExamId == exam.CourseExamId);
        if (!readiness.ClosConfirmed)
        {
            readiness.Reasons.Add("The HOD has not confirmed this exam's CLOs.");
        }

        // ? Coverage matters only until the scope is locked; afterwards the locked common topics apply
        List<VwRequiredCoverage> required = await _db.VwRequiredCoverages.AsNoTracking().Where(r => r.CourseExamId == exam.CourseExamId).ToListAsync();
        readiness.SectionsRequired = required.Count;
        readiness.SectionsSubmitted = required.Count(r => r.SubmissionStatus == "SUBMITTED");
        if (exam.ScopeLockedAt == null)
        {
            foreach (string section in await GetSectionsWithoutTeacherAsync(exam))
            {
                readiness.Reasons.Add($"Section {section} has no teacher, so its coverage cannot be recorded.");
            }

            foreach (VwRequiredCoverage missing in required.Where(r => r.SubmissionStatus != "SUBMITTED").OrderBy(r => r.SectionName))
            {
                string label = $"{missing.SectionName} ({missing.FullName})";
                readiness.MissingSections.Add(label);
                readiness.Reasons.Add($"Coverage not submitted for {label}.");
            }

            if (required.Count == 0)
            {
                readiness.Reasons.Add("No teacher currently teaches this course.");
            }
        }

        List<OutlineTopicResponse> common = await GetCommonTopicsAsync(exam, null);
        readiness.CommonTopicCount = common.Count;
        if (exam.ScopeLockedAt == null && readiness.MissingSections.Count == 0 && required.Count > 0 && common.Count == 0)
        {
            readiness.Reasons.Add("The sections share no covered topic, so the common paper has nothing to test.");
        }

        readiness.CanStartDrafting = readiness.Reasons.Count == 0;
        return readiness;
    }

    // ---------- Drafting gate ----------

    // * The setter starts the first (or next) draft; refused with the reasons while coverage is incomplete
    public async Task<DraftStartedResponse> StartDraftingAsync(ActorContext actor, int paperId, StartDraftingRequest request)
    {
        var paper = await _db.Papers.AsNoTracking()
            .Where(p => p.PaperId == paperId && p.DeletedAt == null)
            .Select(p => new { p.PaperId, p.CourseExamId })
            .FirstOrDefaultAsync();
        if (paper == null)
        {
            throw new ApiException(StatusCodes.Status404NotFound, ErrorCodes.NotFound, "Paper not found.");
        }

        // ! Only the current setter drafts the paper
        bool isSetter = await _db.PaperAssignments.AsNoTracking().AnyAsync(a => a.PaperId == paperId && a.EndedAt == null && a.SetterUserId == actor.UserId);
        if (!isSetter)
        {
            throw new ApiException(StatusCodes.Status403Forbidden, ErrorCodes.Forbidden, "Only the assigned setter can start drafting this paper.");
        }

        bool editableDraftExists = await _db.PaperVersions.AsNoTracking().AnyAsync(v => v.PaperId == paperId && v.FrozenAt == null);
        if (editableDraftExists)
        {
            throw new ApiException(StatusCodes.Status409Conflict, ErrorCodes.Conflict, "An editable draft already exists; open it instead.");
        }

        VwCourseExam exam = await FindExamAsync(paper.CourseExamId);
        DraftingReadinessResponse readiness = await GetReadinessAsync(exam);
        if (!readiness.CanStartDrafting)
        {
            Dictionary<string, string[]> errors = new Dictionary<string, string[]> { ["Drafting"] = readiness.Reasons.ToArray() };
            throw new ApiException(StatusCodes.Status409Conflict, ErrorCodes.DraftingBlocked, "Drafting cannot start yet.", errors);
        }

        string reason = string.IsNullOrWhiteSpace(request.Reason) ? "Initial draft" : request.Reason.Trim();
        await StoredProcedure.ExecuteAsync(_db, "dbo.usp_StartPaperRevision",
            new SqlParameter("@ActorId", SqlDbType.Int) { Value = actor.UserId },
            new SqlParameter("@PaperId", SqlDbType.Int) { Value = paperId },
            new SqlParameter("@Reason", SqlDbType.NVarChar, 500) { Value = reason });

        VwPaperVersionSummary version = await _db.VwPaperVersionSummaries.AsNoTracking()
            .Where(v => v.PaperId == paperId)
            .OrderByDescending(v => v.RevisionNumber)
            .FirstAsync();

        VwCourseExam lockedExam = await FindExamAsync(paper.CourseExamId);
        DraftStartedResponse response = new DraftStartedResponse();
        response.PaperId = paperId;
        response.PaperVersionId = version.PaperVersionId;
        response.RevisionNumber = version.RevisionNumber;
        response.RequiredMarks = version.RequiredMarksSnapshot;
        response.DurationMinutes = version.DurationMinutesSnapshot;
        response.CommonTopics = await GetCommonTopicsAsync(lockedExam, null);

        _logger.LogInformation("Setter {UserId} started revision {Revision} of paper {PaperId} with {Topics} locked common topics",
            actor.UserId, version.RevisionNumber, paperId, response.CommonTopics.Count);
        return response;
    }

    // ---------- Helpers ----------

    // ! Same scope as dbo.fn_CanAccessExam, but judged by the session's active role
    private async Task RequireViewAccessAsync(ActorContext actor, VwCourseExam exam)
    {
        if (actor.IsRole(RoleCodes.Director) || actor.IsRole(RoleCodes.DataCell))
        {
            return;
        }

        if (actor.IsRole(RoleCodes.Hod) && (actor.DepartmentId == null || actor.DepartmentId == exam.LeadDepartmentId))
        {
            return;
        }

        if (actor.IsRole(RoleCodes.Teacher) && (await GetMySectionsAsync(actor.UserId, exam.CourseExamId)).Count > 0)
        {
            return;
        }

        throw new ApiException(StatusCodes.Status403Forbidden, ErrorCodes.Forbidden, $"You do not have access to {exam.CourseCode}.");
    }

    private async Task<List<VwRequiredCoverage>> GetMySectionsAsync(int teacherId, int examId)
    {
        return await _db.VwRequiredCoverages.AsNoTracking()
            .Where(r => r.CourseExamId == examId && r.TeacherUserId == teacherId)
            .ToListAsync();
    }

    // ? Locked topics after drafting starts; computed topics (vw_ComputedCommonTopic) before
    private async Task<List<OutlineTopicResponse>> GetCommonTopicsAsync(VwCourseExam exam, List<OutlineTopicResponse>? outline)
    {
        List<int> ids;
        if (exam.ScopeLockedAt != null)
        {
            ids = await _db.ExamCommonTopics.AsNoTracking().Where(t => t.CourseExamId == exam.CourseExamId).Select(t => t.TopicId).ToListAsync();
        }
        else
        {
            ids = await _db.VwComputedCommonTopics.AsNoTracking().Where(t => t.CourseExamId == exam.CourseExamId).Select(t => t.TopicId).ToListAsync();
        }

        outline ??= await GetOutlineTopicsAsync(exam.OutlineId);
        return outline.Where(t => ids.Contains(t.TopicId)).ToList();
    }

    private async Task<List<string>> GetSectionsWithoutTeacherAsync(VwCourseExam exam)
    {
        return await _db.OfferingSections.AsNoTracking()
            .Where(os => os.OfferingId == exam.OfferingId
                && !_db.VwRequiredCoverages.Any(r => r.CourseExamId == exam.CourseExamId && r.SectionId == os.SectionId))
            .Select(os => os.Section.SectionName)
            .OrderBy(name => name)
            .ToListAsync();
    }

    private async Task<List<OutlineTopicResponse>> GetOutlineTopicsAsync(int outlineId)
    {
        return await _db.Topics.AsNoTracking()
            .Where(t => t.OutlineId == outlineId)
            .OrderBy(t => t.SortOrder).ThenBy(t => t.TopicId)
            .Select(t => new OutlineTopicResponse
            {
                TopicId = t.TopicId,
                TopicTitle = t.TopicTitle,
                ParentTopicId = t.ParentTopicId,
                WeekNumber = t.WeekNumber,
                SortOrder = t.SortOrder
            })
            .ToListAsync();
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

    private static DateTime? AsUtc(DateTime? value)
    {
        return value == null ? null : DateTime.SpecifyKind(value.Value, DateTimeKind.Utc);
    }
}
