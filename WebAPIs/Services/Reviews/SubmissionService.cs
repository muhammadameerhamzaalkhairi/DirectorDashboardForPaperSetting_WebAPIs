using System.Data;
using System.Globalization;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using WebAPIs.Data;
using WebAPIs.Errors;
using WebAPIs.Models;
using WebAPIs.Models.Auth;
using WebAPIs.Models.Reviews;
using WebAPIs.Models.Workspace;
using WebAPIs.Services.Auth;
using WebAPIs.Services.Common;
using WebAPIs.Services.Workspace;

namespace WebAPIs.Services.Reviews;

// * Pre-submit checklist, submission, HOD CLO alignment checks and Director deadline extensions
// ? The checklist mirrors dbo.usp_SubmitPaper / dbo.usp_FreezeReviewVersion so the setter sees every
// ? problem at once instead of the first procedure error.
public class SubmissionService
{
    private const string AlignedStatus = "ALIGNED";

    private readonly BiitDbContext _db;
    private readonly PaperWorkspaceService _workspace;
    private readonly DirectorAuthority _directorAuthority;
    private readonly AppTimeZone _timeZone;
    private readonly ILogger<SubmissionService> _logger;

    public SubmissionService(BiitDbContext db, PaperWorkspaceService workspace, DirectorAuthority directorAuthority, AppTimeZone timeZone, ILogger<SubmissionService> logger)
    {
        _db = db;
        _workspace = workspace;
        _directorAuthority = directorAuthority;
        _timeZone = timeZone;
        _logger = logger;
    }

    // ---------- Checklist and submit ----------

    public async Task<SubmissionChecklistResponse> GetChecklistAsync(ActorContext actor, int versionId)
    {
        VwCourseExam exam = await _workspace.RequireReaderAsync(actor, versionId);
        return await BuildChecklistAsync(versionId, exam);
    }

    public async Task<SubmissionResultResponse> SubmitAsync(ActorContext actor, int versionId, SubmitPaperRequest request)
    {
        VwCourseExam exam = await _workspace.RequireEditingSetterAsync(actor, versionId, request.ExpectedRowVersion);
        SubmissionChecklistResponse checklist = await BuildChecklistAsync(versionId, exam);
        if (!checklist.CanSubmit)
        {
            Dictionary<string, string[]> errors = new Dictionary<string, string[]>();
            foreach (ChecklistItemResponse item in checklist.Items.Where(i => !i.Passed))
            {
                errors[item.Label] = item.Details.ToArray();
            }

            throw new ApiException(StatusCodes.Status409Conflict, ErrorCodes.SubmissionBlocked, "Complete the checklist before submitting.", errors);
        }

        Dictionary<string, object?> row = await _workspace.RunSetterProcedureRowAsync(versionId, request.ExpectedRowVersion, "dbo.usp_SubmitPaper",
            new SqlParameter("@ActorId", SqlDbType.Int) { Value = actor.UserId },
            new SqlParameter("@VersionId", SqlDbType.Int) { Value = versionId },
            new SqlParameter("@ExpectedRowVersion", SqlDbType.Binary, 8) { Value = PaperWorkspaceService.RowVersionBytes(request.ExpectedRowVersion) });

        var version = await _db.PaperVersions.AsNoTracking()
            .Where(v => v.PaperVersionId == versionId)
            .Select(v => new { v.PaperId, v.RevisionNumber, v.Paper.WorkflowStatus })
            .FirstAsync();
        SubmissionResultResponse result = new SubmissionResultResponse
        {
            SubmissionId = Convert.ToInt32(row["submission_id"]),
            PaperId = version.PaperId,
            PaperVersionId = versionId,
            RevisionNumber = version.RevisionNumber,
            PaperStatus = version.WorkflowStatus
        };

        _logger.LogInformation("Setter {UserId} submitted revision {Revision} of paper {PaperId} (submission {SubmissionId})",
            actor.UserId, result.RevisionNumber, result.PaperId, result.SubmissionId);
        return result;
    }

    // * One checklist: draft state, deadline, total marks, scored parts, common topics, CLO mappings and CLO checks
    private async Task<SubmissionChecklistResponse> BuildChecklistAsync(int versionId, VwCourseExam exam)
    {
        var version = await _db.PaperVersions.AsNoTracking()
            .Where(v => v.PaperVersionId == versionId)
            .Select(v => new { v.PaperId, v.RevisionNumber, v.FrozenAt, v.RequiredMarksSnapshot, v.Paper.WorkflowStatus })
            .FirstAsync();
        int latestRevision = await _db.PaperVersions.AsNoTracking().Where(v => v.PaperId == version.PaperId).MaxAsync(v => v.RevisionNumber);
        DateTime? dueAt = await _db.PaperAssignments.AsNoTracking()
            .Where(a => a.PaperId == version.PaperId && a.EndedAt == null)
            .Select(a => a.DueAt)
            .FirstOrDefaultAsync();

        var items = await _db.PaperItems.AsNoTracking()
            .Where(i => i.PaperVersionId == versionId && i.Placement == Placements.Main)
            .OrderBy(i => i.SortOrder)
            .Select(i => new { i.PaperItemId, i.QuestionVersionId })
            .ToListAsync();
        Dictionary<int, int> numbers = new Dictionary<int, int>();
        for (int index = 0; index < items.Count; index++)
        {
            numbers[items[index].QuestionVersionId] = index + 1;
        }

        List<int> questionVersionIds = items.Select(i => i.QuestionVersionId).ToList();
        var parts = await _db.QuestionParts.AsNoTracking()
            .Where(p => questionVersionIds.Contains(p.QuestionVersionId) && p.PartKind == "ITEM")
            .Select(p => new { p.QuestionPartId, p.QuestionVersionId, p.PartLabel, p.TopicId, p.Marks })
            .ToListAsync();
        HashSet<int> commonTopics = (await _db.ExamCommonTopics.AsNoTracking()
            .Where(t => t.CourseExamId == exam.CourseExamId)
            .Select(t => t.TopicId)
            .ToListAsync()).ToHashSet();
        var mappings = await _db.CloMappings.AsNoTracking()
            .Where(m => questionVersionIds.Contains(m.QuestionVersionId))
            .Select(m => new
            {
                m.MappingId,
                m.QuestionVersionId,
                m.QuestionPartId,
                m.ExamClo.Clo.CloCode,
                Status = _db.VwLatestClochecks.Where(c => c.MappingId == m.MappingId).Select(c => c.CheckStatus).FirstOrDefault()
            })
            .ToListAsync();

        SubmissionChecklistResponse checklist = new SubmissionChecklistResponse();
        checklist.PaperVersionId = versionId;
        checklist.DueAtLocal = dueAt == null ? null : _timeZone.FromUtc(dueAt.Value).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

        // * 1. Only the latest unfrozen draft is submitted
        ChecklistItemResponse draft = NewItem("draft", "Draft ready to submit");
        if (version.WorkflowStatus != "DRAFT")
        {
            draft.Details.Add($"The paper is {version.WorkflowStatus.ToLowerInvariant().Replace('_', ' ')}.");
        }
        else if (version.FrozenAt != null || version.RevisionNumber != latestRevision)
        {
            draft.Details.Add("Only the latest unfrozen revision can be submitted.");
        }

        // * 2. Deadline still open
        ChecklistItemResponse deadline = NewItem("deadline", "Deadline open");
        if (dueAt == null)
        {
            deadline.Details.Add("No deadline yet: Data Cell has not published this exam's datesheet.");
        }
        else if (dueAt.Value < DateTime.UtcNow)
        {
            deadline.Details.Add($"The deadline passed on {checklist.DueAtLocal} (Pakistan time). Ask the Director to extend it.");
        }

        // * 3. Total marks of MAIN questions equal the required marks
        decimal mainMarks = parts.Sum(p => p.Marks ?? 0);
        ChecklistItemResponse marks = NewItem("marks", "Total marks");
        if (items.Count == 0)
        {
            marks.Details.Add("Add at least one MAIN question.");
        }
        else if (mainMarks != version.RequiredMarksSnapshot)
        {
            marks.Details.Add($"MAIN questions total {mainMarks:0.##} marks; the exam requires {version.RequiredMarksSnapshot:0.##}.");
        }

        // * 4-6. Scored parts, common topics, CLO mappings
        ChecklistItemResponse scored = NewItem("scoredParts", "Every question has scored parts");
        ChecklistItemResponse topics = NewItem("commonTopics", "Common-topic coverage");
        ChecklistItemResponse mapped = NewItem("cloMappings", "Every scored part mapped to a CLO");
        foreach (var item in items)
        {
            int number = numbers[item.QuestionVersionId];
            var itemParts = parts.Where(p => p.QuestionVersionId == item.QuestionVersionId).ToList();
            if (itemParts.Count == 0)
            {
                scored.Details.Add($"Q{number} has no part with marks.");
            }

            foreach (var part in itemParts)
            {
                if (part.TopicId == null || !commonTopics.Contains(part.TopicId.Value))
                {
                    topics.Details.Add($"Q{number} part {part.PartLabel} uses a topic outside the locked common topics.");
                }

                bool covered = mappings.Any(m => m.QuestionVersionId == item.QuestionVersionId && (m.QuestionPartId == null || m.QuestionPartId == part.QuestionPartId));
                if (!covered)
                {
                    mapped.Details.Add($"Q{number} part {part.PartLabel} has no CLO mapping.");
                }
            }
        }

        // * 7. Every claimed CLO mapping has an ALIGNED check
        ChecklistItemResponse checks = NewItem("cloChecks", "CLO checks aligned");
        foreach (var mapping in mappings.OrderBy(m => numbers[m.QuestionVersionId]))
        {
            if (mapping.Status != AlignedStatus)
            {
                string state = mapping.Status == null ? "not checked yet" : mapping.Status.ToLowerInvariant().Replace('_', ' ');
                checks.Details.Add($"Q{numbers[mapping.QuestionVersionId]} {mapping.CloCode} mapping is {state} (HOD check needed).");
            }
        }

        checklist.Items.AddRange(new[] { draft, deadline, marks, scored, topics, mapped, checks });

        // * 8. No assigned question is still waiting to be written
        // ? A frozen version was already submitted without open positions
        if (version.FrozenAt == null && await _workspace.AssignmentsAvailableAsync())
        {
            var waiting = await _db.QuestionAssignments.AsNoTracking()
                .Where(a => a.PaperId == version.PaperId && a.QuestionId == null && a.CancelledAt == null)
                .OrderBy(a => a.SortOrder)
                .Select(a => a.AssignedToUser.FullName)
                .ToListAsync();
            ChecklistItemResponse assigned = NewItem("assignments", "Assigned questions written");
            foreach (string teacher in waiting)
            {
                assigned.Details.Add($"A question assigned to {teacher} has not been written yet.");
            }

            checklist.Items.Add(assigned);
        }

        foreach (ChecklistItemResponse item in checklist.Items)
        {
            item.Passed = item.Details.Count == 0;
        }

        checklist.CanSubmit = checklist.Items.All(i => i.Passed);
        return checklist;
    }

    private static ChecklistItemResponse NewItem(string key, string label)
    {
        return new ChecklistItemResponse { Key = key, Label = label };
    }

    // ---------- CLO alignment checks ----------

    // * Every CLO mapping in this version with its latest check
    public async Task<List<CloCheckResponse>> GetCloChecksAsync(ActorContext actor, int versionId)
    {
        await _workspace.RequireReaderAsync(actor, versionId);
        var items = await _db.PaperItems.AsNoTracking()
            .Where(i => i.PaperVersionId == versionId && i.Placement != Placements.Trash)
            .OrderBy(i => i.Placement).ThenBy(i => i.SortOrder)
            .Select(i => new { i.PaperItemId, i.Placement, i.QuestionVersionId, i.QuestionVersion.PromptText })
            .ToListAsync();

        List<CloCheckResponse> list = new List<CloCheckResponse>();
        foreach (string placement in new[] { Placements.Main, Placements.Extra })
        {
            int number = 0;
            foreach (var item in items.Where(i => i.Placement == placement))
            {
                number++;
                var mappings = await _db.CloMappings.AsNoTracking()
                    .Where(m => m.QuestionVersionId == item.QuestionVersionId)
                    .OrderBy(m => m.MappingId)
                    .Select(m => new
                    {
                        m.MappingId,
                        PartLabel = m.QuestionPart == null ? null : m.QuestionPart.PartLabel,
                        PartText = m.QuestionPart == null ? null : m.QuestionPart.PartText,
                        m.ExamClo.Clo.CloCode,
                        m.ExamClo.Clo.CloStatement,
                        Latest = _db.VwLatestClochecks.Where(c => c.MappingId == m.MappingId).Select(c => new { c.CheckStatus, c.Explanation, c.CheckerVersion, c.CheckedAt }).FirstOrDefault()
                    })
                    .ToListAsync();
                foreach (var mapping in mappings)
                {
                    list.Add(new CloCheckResponse
                    {
                        MappingId = mapping.MappingId,
                        PaperItemId = item.PaperItemId,
                        Placement = item.Placement,
                        QuestionNumber = number,
                        QuestionText = item.PromptText,
                        PartLabel = mapping.PartLabel,
                        PartText = mapping.PartText,
                        CloCode = mapping.CloCode,
                        CloStatement = mapping.CloStatement,
                        Status = mapping.Latest?.CheckStatus,
                        Explanation = mapping.Latest?.Explanation,
                        CheckedBy = mapping.Latest?.CheckerVersion,
                        CheckedAtUtc = mapping.Latest == null ? null : DateTime.SpecifyKind(mapping.Latest.CheckedAt, DateTimeKind.Utc)
                    });
                }
            }
        }

        return list;
    }

    // * HOD records an explained alignment decision for one mapping (dbo.usp_ReviewCLOMapping)
    public async Task<CloCheckResponse> RecordCloCheckAsync(ActorContext actor, int mappingId, RecordCloCheckRequest request)
    {
        var mapping = await _db.CloMappings.AsNoTracking()
            .Where(m => m.MappingId == mappingId)
            .Select(m => new { m.MappingId, m.ExamClo.CourseExam.Offering.LeadDepartmentId })
            .FirstOrDefaultAsync();
        if (mapping == null)
        {
            throw new ApiException(StatusCodes.Status404NotFound, ErrorCodes.NotFound, "CLO mapping not found.");
        }

        // ! Only the HOD of the course's department checks alignment
        if (!actor.IsRole(RoleCodes.Hod) || (actor.DepartmentId != null && actor.DepartmentId != mapping.LeadDepartmentId))
        {
            throw new ApiException(StatusCodes.Status403Forbidden, ErrorCodes.Forbidden, "Only the HOD of this course's department can check CLO alignment.");
        }

        await StoredProcedure.ExecuteAsync(_db, "dbo.usp_ReviewCLOMapping",
            new SqlParameter("@ActorId", SqlDbType.Int) { Value = actor.UserId },
            new SqlParameter("@MappingId", SqlDbType.Int) { Value = mappingId },
            new SqlParameter("@Status", SqlDbType.NVarChar, 30) { Value = request.Status },
            new SqlParameter("@Explanation", SqlDbType.NVarChar, -1) { Value = request.Explanation.Trim() });

        _logger.LogInformation("HOD {UserId} recorded {Status} for CLO mapping {MappingId}", actor.UserId, request.Status, mappingId);
        var latest = await _db.VwLatestClochecks.AsNoTracking().Where(c => c.MappingId == mappingId).FirstAsync();
        return new CloCheckResponse
        {
            MappingId = mappingId,
            Status = latest.CheckStatus,
            Explanation = latest.Explanation,
            CheckedBy = latest.CheckerVersion,
            CheckedAtUtc = DateTime.SpecifyKind(latest.CheckedAt, DateTimeKind.Utc)
        };
    }

    // ---------- Deadlines ----------

    // * Director (or Acting Director) extends one paper's deadline; previous and new deadline, reason and person are recorded
    public async Task<DeadlineChangeResponse> ExtendDeadlineAsync(ActorContext actor, int paperId, ExtendDeadlineRequest request)
    {
        int? delegationId = await _directorAuthority.RequireAsync(actor);
        var assignment = await _db.PaperAssignments.AsNoTracking()
            .Where(a => a.PaperId == paperId && a.EndedAt == null && a.Paper.DeletedAt == null)
            .Select(a => new { a.AssignmentId, a.DueAt, a.Paper.WorkflowStatus })
            .FirstOrDefaultAsync();
        if (assignment == null)
        {
            throw new ApiException(StatusCodes.Status404NotFound, ErrorCodes.NotFound, "This paper has no current setter.");
        }

        if (assignment.DueAt == null)
        {
            throw new ApiException(StatusCodes.Status409Conflict, ErrorCodes.Conflict, "This paper has no deadline yet; Data Cell has not published its datesheet.");
        }

        if (!new[] { "ASSIGNED", "DRAFT", "CHANGES_REQUESTED" }.Contains(assignment.WorkflowStatus))
        {
            throw new ApiException(StatusCodes.Status409Conflict, ErrorCodes.Conflict, "Only a paper that is still being prepared can get a new deadline.");
        }

        DateTime newDueUtc = request.NewDueAt!.Value.UtcDateTime;
        newDueUtc = new DateTime(newDueUtc.Ticks - newDueUtc.Ticks % TimeSpan.TicksPerSecond, DateTimeKind.Utc);
        if (newDueUtc <= assignment.DueAt.Value || newDueUtc <= DateTime.UtcNow)
        {
            throw new ApiException(StatusCodes.Status400BadRequest, ErrorCodes.ValidationFailed, "Choose a future deadline later than the current one.");
        }

        int extensionId = await StoredProcedure.ExecuteForIdAsync(_db, "dbo.usp_ExtendPaperDeadline",
            new SqlParameter("@ActorId", SqlDbType.Int) { Value = actor.UserId },
            new SqlParameter("@AssignmentId", SqlDbType.Int) { Value = assignment.AssignmentId },
            new SqlParameter("@ExpectedDueAt", SqlDbType.DateTime2) { Value = assignment.DueAt.Value },
            new SqlParameter("@NewDueAt", SqlDbType.DateTime2) { Value = newDueUtc },
            new SqlParameter("@Reason", SqlDbType.NVarChar, -1) { Value = request.Reason.Trim() },
            new SqlParameter("@DelegationId", SqlDbType.Int) { Value = (object?)delegationId ?? DBNull.Value });

        _logger.LogInformation("User {UserId} extended paper {PaperId} deadline (extension {ExtensionId})", actor.UserId, paperId, extensionId);
        return (await GetDeadlineHistoryAsync(actor, paperId)).First(h => h.ExtensionId == extensionId);
    }

    // * Deadline changes of one paper, newest first (Director, the department's HOD, and the paper's teachers)
    public async Task<List<DeadlineChangeResponse>> GetDeadlineHistoryAsync(ActorContext actor, int paperId)
    {
        var paper = await _db.Papers.AsNoTracking()
            .Where(p => p.PaperId == paperId && p.DeletedAt == null)
            .Select(p => new { p.PaperId, p.CourseExam.Offering.LeadDepartmentId })
            .FirstOrDefaultAsync();
        if (paper == null)
        {
            throw new ApiException(StatusCodes.Status404NotFound, ErrorCodes.NotFound, "Paper not found.");
        }

        bool allowed = await _directorAuthority.HasAuthorityAsync(actor)
            || (actor.IsRole(RoleCodes.Hod) && (actor.DepartmentId == null || actor.DepartmentId == paper.LeadDepartmentId))
            || (actor.IsRole(RoleCodes.Teacher) && await _db.PaperParticipants.AsNoTracking().AnyAsync(p => p.PaperId == paperId && p.TeacherUserId == actor.UserId && p.LeftAt == null));
        if (!allowed)
        {
            throw new ApiException(StatusCodes.Status403Forbidden, ErrorCodes.Forbidden, "You do not have access to this paper.");
        }

        var rows = await _db.PaperDeadlineExtensions.AsNoTracking()
            .Where(h => h.Assignment.PaperId == paperId)
            .OrderByDescending(h => h.ExtensionId)
            .Select(h => new { h.ExtensionId, h.PreviousDueAt, h.NewDueAt, h.Reason, h.ChangedByUser.FullName, h.DelegationId, h.ChangedAt })
            .ToListAsync();
        return rows.Select(h => new DeadlineChangeResponse
        {
            ExtensionId = h.ExtensionId,
            PreviousDueAtUtc = DateTime.SpecifyKind(h.PreviousDueAt, DateTimeKind.Utc),
            NewDueAtUtc = DateTime.SpecifyKind(h.NewDueAt, DateTimeKind.Utc),
            PreviousDueAtLocal = _timeZone.FromUtc(h.PreviousDueAt).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
            NewDueAtLocal = _timeZone.FromUtc(h.NewDueAt).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
            Reason = h.Reason,
            ChangedBy = h.FullName,
            DelegationId = h.DelegationId,
            ChangedAtUtc = DateTime.SpecifyKind(h.ChangedAt, DateTimeKind.Utc)
        }).ToList();
    }
}
