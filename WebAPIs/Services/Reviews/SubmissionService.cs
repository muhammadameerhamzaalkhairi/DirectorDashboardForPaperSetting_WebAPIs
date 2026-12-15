using System.Data;
using System.Globalization;
using System.Text.Json;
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

    // * Rows returned by the raw SQL of the read methods
    private class ChecklistVersionRow
    {
        public int PaperId { get; set; }

        public int RevisionNumber { get; set; }

        public DateTime? FrozenAt { get; set; }

        public decimal RequiredMarksSnapshot { get; set; }

        public string WorkflowStatus { get; set; } = null!;
    }

    private class MainItemRow
    {
        public int PaperItemId { get; set; }

        public int QuestionVersionId { get; set; }
    }

    private class ScoredPartRow
    {
        public int QuestionPartId { get; set; }

        public int QuestionVersionId { get; set; }

        public string PartLabel { get; set; } = null!;

        public int? TopicId { get; set; }

        public decimal? Marks { get; set; }
    }

    private class CheckedMappingRow
    {
        public int MappingId { get; set; }

        public int QuestionVersionId { get; set; }

        public int? QuestionPartId { get; set; }

        public string CloCode { get; set; } = null!;

        public string? Status { get; set; }
    }

    private class CheckItemRow
    {
        public int PaperItemId { get; set; }

        public string Placement { get; set; } = null!;

        public int QuestionVersionId { get; set; }

        public string PromptText { get; set; } = null!;
    }

    private class QuestionMappingRow
    {
        public int MappingId { get; set; }

        public string? PartLabel { get; set; }

        public string? PartText { get; set; }

        public string CloCode { get; set; } = null!;

        public string CloStatement { get; set; } = null!;

        public string? CheckStatus { get; set; }

        public string? Explanation { get; set; }

        public string? CheckerVersion { get; set; }

        public DateTime? CheckedAt { get; set; }
    }

    private class PaperDepartmentRow
    {
        public int PaperId { get; set; }

        public int LeadDepartmentId { get; set; }
    }

    private class ExtensionRow
    {
        public int ExtensionId { get; set; }

        public DateTime PreviousDueAt { get; set; }

        public DateTime NewDueAt { get; set; }

        public string Reason { get; set; } = null!;

        public string FullName { get; set; } = null!;

        public int? DelegationId { get; set; }

        public DateTime ChangedAt { get; set; }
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

        // ORIGINAL LINQ (kept for reference)
        // var version = await _db.PaperVersions.AsNoTracking()
        //     .Where(v => v.PaperVersionId == versionId)
        //     .Select(v => new { v.PaperId, v.RevisionNumber, v.Paper.WorkflowStatus })
        //     .FirstAsync();
        List<SubmittedVersionRow> submittedRows = await _db.Database
            .SqlQuery<SubmittedVersionRow>($@"
                SELECT TOP (1) v.paper_id AS PaperId, v.revision_number AS RevisionNumber, p.workflow_status AS WorkflowStatus
                FROM dbo.PAPER_VERSION AS v
                INNER JOIN dbo.PAPER AS p ON p.paper_id = v.paper_id
                WHERE v.paper_version_id = {versionId}")
            .ToListAsync();
        SubmittedVersionRow version = submittedRows.First();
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
        // ORIGINAL LINQ (kept for reference)
        // var version = await _db.PaperVersions.AsNoTracking()
        //     .Where(v => v.PaperVersionId == versionId)
        //     .Select(v => new { v.PaperId, v.RevisionNumber, v.FrozenAt, v.RequiredMarksSnapshot, v.Paper.WorkflowStatus })
        //     .FirstAsync();
        List<ChecklistVersionRow> versionRows = await _db.Database
            .SqlQuery<ChecklistVersionRow>($@"
                SELECT TOP (1)
                    v.paper_id AS PaperId,
                    v.revision_number AS RevisionNumber,
                    v.frozen_at AS FrozenAt,
                    v.required_marks_snapshot AS RequiredMarksSnapshot,
                    p.workflow_status AS WorkflowStatus
                FROM dbo.PAPER_VERSION AS v
                INNER JOIN dbo.PAPER AS p ON p.paper_id = v.paper_id
                WHERE v.paper_version_id = {versionId}")
            .ToListAsync();
        ChecklistVersionRow version = versionRows.First();
        // ORIGINAL LINQ (kept for reference)
        // int latestRevision = await _db.PaperVersions.AsNoTracking().Where(v => v.PaperId == version.PaperId).MaxAsync(v => v.RevisionNumber);
        List<int> latestRevisions = await _db.Database
            .SqlQuery<int>($@"SELECT MAX(revision_number) AS Value FROM dbo.PAPER_VERSION WHERE paper_id = {version.PaperId}")
            .ToListAsync();
        int latestRevision = latestRevisions[0];
        // ORIGINAL LINQ (kept for reference)
        // DateTime? dueAt = await _db.PaperAssignments.AsNoTracking()
        //     .Where(a => a.PaperId == version.PaperId && a.EndedAt == null)
        //     .Select(a => a.DueAt)
        //     .FirstOrDefaultAsync();
        List<DateTime?> dueRows = await _db.Database
            .SqlQuery<DateTime?>($@"
                SELECT TOP (1) due_at AS Value
                FROM dbo.PAPER_ASSIGNMENT
                WHERE paper_id = {version.PaperId} AND ended_at IS NULL")
            .ToListAsync();
        DateTime? dueAt = dueRows.Count > 0 ? dueRows[0] : null;

        // ORIGINAL LINQ (kept for reference)
        // var items = await _db.PaperItems.AsNoTracking()
        //     .Where(i => i.PaperVersionId == versionId && i.Placement == Placements.Main)
        //     .OrderBy(i => i.SortOrder)
        //     .Select(i => new { i.PaperItemId, i.QuestionVersionId })
        //     .ToListAsync();
        List<MainItemRow> items = await _db.Database
            .SqlQuery<MainItemRow>($@"
                SELECT paper_item_id AS PaperItemId, question_version_id AS QuestionVersionId
                FROM dbo.PAPER_ITEM
                WHERE paper_version_id = {versionId} AND placement = N'MAIN'
                ORDER BY sort_order")
            .ToListAsync();
        Dictionary<int, int> numbers = new Dictionary<int, int>();
        for (int index = 0; index < items.Count; index++)
        {
            numbers[items[index].QuestionVersionId] = index + 1;
        }

        List<int> questionVersionIds = items.Select(i => i.QuestionVersionId).ToList();
        // ORIGINAL LINQ (kept for reference)
        // var parts = await _db.QuestionParts.AsNoTracking()
        //     .Where(p => questionVersionIds.Contains(p.QuestionVersionId) && p.PartKind == "ITEM")
        //     .Select(p => new { p.QuestionPartId, p.QuestionVersionId, p.PartLabel, p.TopicId, p.Marks })
        //     .ToListAsync();
        string questionVersionIdsJson = JsonSerializer.Serialize(questionVersionIds);
        List<ScoredPartRow> parts = await _db.Database
            .SqlQuery<ScoredPartRow>($@"
                SELECT
                    question_part_id AS QuestionPartId,
                    question_version_id AS QuestionVersionId,
                    part_label AS PartLabel,
                    topic_id AS TopicId,
                    marks AS Marks
                FROM dbo.QUESTION_PART
                WHERE question_version_id IN (SELECT CAST(value AS int) FROM OPENJSON({questionVersionIdsJson}))
                    AND part_kind = N'ITEM'")
            .ToListAsync();
        // ORIGINAL LINQ (kept for reference)
        // HashSet<int> commonTopics = (await _db.ExamCommonTopics.AsNoTracking()
        //     .Where(t => t.CourseExamId == exam.CourseExamId)
        //     .Select(t => t.TopicId)
        //     .ToListAsync()).ToHashSet();
        HashSet<int> commonTopics = (await _db.Database
            .SqlQuery<int>($@"SELECT topic_id AS Value FROM dbo.EXAM_COMMON_TOPIC WHERE course_exam_id = {exam.CourseExamId}")
            .ToListAsync()).ToHashSet();
        // ORIGINAL LINQ (kept for reference)
        // var mappings = await _db.CloMappings.AsNoTracking()
        //     .Where(m => questionVersionIds.Contains(m.QuestionVersionId))
        //     .Select(m => new
        //     {
        //         m.MappingId,
        //         m.QuestionVersionId,
        //         m.QuestionPartId,
        //         m.ExamClo.Clo.CloCode,
        //         Status = _db.VwLatestClochecks.Where(c => c.MappingId == m.MappingId).Select(c => c.CheckStatus).FirstOrDefault()
        //     })
        //     .ToListAsync();
        List<CheckedMappingRow> mappings = await _db.Database
            .SqlQuery<CheckedMappingRow>($@"
                SELECT
                    m.mapping_id AS MappingId,
                    m.question_version_id AS QuestionVersionId,
                    m.question_part_id AS QuestionPartId,
                    c.clo_code AS CloCode,
                    (SELECT TOP (1) k.check_status FROM dbo.vw_LatestCLOCheck AS k WHERE k.mapping_id = m.mapping_id) AS Status
                FROM dbo.CLO_MAPPING AS m
                INNER JOIN dbo.EXAM_CLO AS e ON e.exam_clo_id = m.exam_clo_id
                INNER JOIN dbo.CLO AS c ON c.clo_id = e.clo_id
                WHERE m.question_version_id IN (SELECT CAST(value AS int) FROM OPENJSON({questionVersionIdsJson}))")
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
        foreach (MainItemRow item in items)
        {
            int number = numbers[item.QuestionVersionId];
            List<ScoredPartRow> itemParts = parts.Where(p => p.QuestionVersionId == item.QuestionVersionId).ToList();
            if (itemParts.Count == 0)
            {
                scored.Details.Add($"Q{number} has no part with marks.");
            }

            foreach (ScoredPartRow part in itemParts)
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
        foreach (CheckedMappingRow mapping in mappings.OrderBy(m => numbers[m.QuestionVersionId]))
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
            // ORIGINAL LINQ (kept for reference)
            // var waiting = await _db.QuestionAssignments.AsNoTracking()
            //     .Where(a => a.PaperId == version.PaperId && a.QuestionId == null && a.CancelledAt == null)
            //     .OrderBy(a => a.SortOrder)
            //     .Select(a => a.AssignedToUser.FullName)
            //     .ToListAsync();
            List<string> waiting = await _db.Database
                .SqlQuery<string>($@"
                    SELECT u.full_name AS Value
                    FROM dbo.QUESTION_ASSIGNMENT AS a
                    INNER JOIN dbo.APP_USER AS u ON u.user_id = a.assigned_to_user_id
                    WHERE a.paper_id = {version.PaperId} AND a.question_id IS NULL AND a.cancelled_at IS NULL
                    ORDER BY a.sort_order")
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
        // ORIGINAL LINQ (kept for reference)
        // var items = await _db.PaperItems.AsNoTracking()
        //     .Where(i => i.PaperVersionId == versionId && i.Placement != Placements.Trash)
        //     .OrderBy(i => i.Placement).ThenBy(i => i.SortOrder)
        //     .Select(i => new { i.PaperItemId, i.Placement, i.QuestionVersionId, i.QuestionVersion.PromptText })
        //     .ToListAsync();
        List<CheckItemRow> items = await _db.Database
            .SqlQuery<CheckItemRow>($@"
                SELECT
                    i.paper_item_id AS PaperItemId,
                    i.placement AS Placement,
                    i.question_version_id AS QuestionVersionId,
                    v.prompt_text AS PromptText
                FROM dbo.PAPER_ITEM AS i
                INNER JOIN dbo.QUESTION_VERSION AS v ON v.question_version_id = i.question_version_id
                WHERE i.paper_version_id = {versionId} AND i.placement <> N'TRASH'
                ORDER BY i.placement, i.sort_order")
            .ToListAsync();

        List<CloCheckResponse> list = new List<CloCheckResponse>();
        foreach (string placement in new[] { Placements.Main, Placements.Extra })
        {
            int number = 0;
            foreach (CheckItemRow item in items.Where(i => i.Placement == placement))
            {
                number++;
                // ORIGINAL LINQ (kept for reference)
                // var mappings = await _db.CloMappings.AsNoTracking()
                //     .Where(m => m.QuestionVersionId == item.QuestionVersionId)
                //     .OrderBy(m => m.MappingId)
                //     .Select(m => new
                //     {
                //         m.MappingId,
                //         PartLabel = m.QuestionPart == null ? null : m.QuestionPart.PartLabel,
                //         PartText = m.QuestionPart == null ? null : m.QuestionPart.PartText,
                //         m.ExamClo.Clo.CloCode,
                //         m.ExamClo.Clo.CloStatement,
                //         Latest = _db.VwLatestClochecks.Where(c => c.MappingId == m.MappingId).Select(c => new { c.CheckStatus, c.Explanation, c.CheckerVersion, c.CheckedAt }).FirstOrDefault()
                //     })
                //     .ToListAsync();
                List<QuestionMappingRow> mappings = await _db.Database
                    .SqlQuery<QuestionMappingRow>($@"
                        SELECT
                            m.mapping_id AS MappingId,
                            p.part_label AS PartLabel,
                            p.part_text AS PartText,
                            c.clo_code AS CloCode,
                            c.clo_statement AS CloStatement,
                            latest.check_status AS CheckStatus,
                            latest.explanation AS Explanation,
                            latest.checker_version AS CheckerVersion,
                            latest.checked_at AS CheckedAt
                        FROM dbo.CLO_MAPPING AS m
                        LEFT JOIN dbo.QUESTION_PART AS p
                            ON p.question_part_id = m.question_part_id AND p.question_version_id = m.question_version_id
                        INNER JOIN dbo.EXAM_CLO AS e ON e.exam_clo_id = m.exam_clo_id
                        INNER JOIN dbo.CLO AS c ON c.clo_id = e.clo_id
                        OUTER APPLY (
                            SELECT TOP (1) k.check_status, k.explanation, k.checker_version, k.checked_at
                            FROM dbo.vw_LatestCLOCheck AS k
                            WHERE k.mapping_id = m.mapping_id) AS latest
                        WHERE m.question_version_id = {item.QuestionVersionId}
                        ORDER BY m.mapping_id")
                    .ToListAsync();
                foreach (QuestionMappingRow mapping in mappings)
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
                        Status = mapping.CheckStatus,
                        Explanation = mapping.Explanation,
                        CheckedBy = mapping.CheckerVersion,
                        CheckedAtUtc = mapping.CheckedAt == null ? null : DateTime.SpecifyKind(mapping.CheckedAt.Value, DateTimeKind.Utc)
                    });
                }
            }
        }

        return list;
    }

    // * HOD records an explained alignment decision for one mapping (dbo.usp_ReviewCLOMapping)
    public async Task<CloCheckResponse> RecordCloCheckAsync(ActorContext actor, int mappingId, RecordCloCheckRequest request)
    {
        // ORIGINAL LINQ (kept for reference)
        // var mapping = await _db.CloMappings.AsNoTracking()
        //     .Where(m => m.MappingId == mappingId)
        //     .Select(m => new { m.MappingId, m.ExamClo.CourseExam.Offering.LeadDepartmentId })
        //     .FirstOrDefaultAsync();
        List<MappingDepartmentRow> mappingRows = await _db.Database
            .SqlQuery<MappingDepartmentRow>($@"
                SELECT TOP (1) m.mapping_id AS MappingId, o.lead_department_id AS LeadDepartmentId
                FROM dbo.CLO_MAPPING AS m
                INNER JOIN dbo.EXAM_CLO AS e ON e.exam_clo_id = m.exam_clo_id
                INNER JOIN dbo.COURSE_EXAM AS ce ON ce.course_exam_id = e.course_exam_id
                INNER JOIN dbo.COURSE_OFFERING AS o ON o.offering_id = ce.offering_id
                WHERE m.mapping_id = {mappingId}")
            .ToListAsync();
        MappingDepartmentRow? mapping = mappingRows.Count > 0 ? mappingRows[0] : null;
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
        // ORIGINAL LINQ (kept for reference)
        // var latest = await _db.VwLatestClochecks.AsNoTracking().Where(c => c.MappingId == mappingId).FirstAsync();
        List<VwLatestClocheck> latestRows = await _db.VwLatestClochecks
            .FromSqlInterpolated($@"
                SELECT TOP (1) check_id, mapping_id, check_status, explanation, checker_version, checked_at
                FROM dbo.vw_LatestCLOCheck
                WHERE mapping_id = {mappingId}")
            .AsNoTracking()
            .ToListAsync();
        VwLatestClocheck latest = latestRows.First();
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
        // ORIGINAL LINQ (kept for reference)
        // var assignment = await _db.PaperAssignments.AsNoTracking()
        //     .Where(a => a.PaperId == paperId && a.EndedAt == null && a.Paper.DeletedAt == null)
        //     .Select(a => new { a.AssignmentId, a.DueAt, a.Paper.WorkflowStatus })
        //     .FirstOrDefaultAsync();
        List<OpenAssignmentRow> assignmentRows = await _db.Database
            .SqlQuery<OpenAssignmentRow>($@"
                SELECT TOP (1) a.assignment_id AS AssignmentId, a.due_at AS DueAt, p.workflow_status AS WorkflowStatus
                FROM dbo.PAPER_ASSIGNMENT AS a
                INNER JOIN dbo.PAPER AS p ON p.paper_id = a.paper_id
                WHERE a.paper_id = {paperId} AND a.ended_at IS NULL AND p.deleted_at IS NULL")
            .ToListAsync();
        OpenAssignmentRow? assignment = assignmentRows.Count > 0 ? assignmentRows[0] : null;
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
        // ORIGINAL LINQ (kept for reference)
        // var paper = await _db.Papers.AsNoTracking()
        //     .Where(p => p.PaperId == paperId && p.DeletedAt == null)
        //     .Select(p => new { p.PaperId, p.CourseExam.Offering.LeadDepartmentId })
        //     .FirstOrDefaultAsync();
        List<PaperDepartmentRow> paperRows = await _db.Database
            .SqlQuery<PaperDepartmentRow>($@"
                SELECT TOP (1) p.paper_id AS PaperId, o.lead_department_id AS LeadDepartmentId
                FROM dbo.PAPER AS p
                INNER JOIN dbo.COURSE_EXAM AS ce ON ce.course_exam_id = p.course_exam_id
                INNER JOIN dbo.COURSE_OFFERING AS o ON o.offering_id = ce.offering_id
                WHERE p.paper_id = {paperId} AND p.deleted_at IS NULL")
            .ToListAsync();
        PaperDepartmentRow? paper = paperRows.Count > 0 ? paperRows[0] : null;
        if (paper == null)
        {
            throw new ApiException(StatusCodes.Status404NotFound, ErrorCodes.NotFound, "Paper not found.");
        }

        // ORIGINAL LINQ (kept for reference)
        // bool allowed = await _directorAuthority.HasAuthorityAsync(actor)
        //     || (actor.IsRole(RoleCodes.Hod) && (actor.DepartmentId == null || actor.DepartmentId == paper.LeadDepartmentId))
        //     || (actor.IsRole(RoleCodes.Teacher) && await _db.PaperParticipants.AsNoTracking().AnyAsync(p => p.PaperId == paperId && p.TeacherUserId == actor.UserId && p.LeftAt == null));
        bool allowed = await _directorAuthority.HasAuthorityAsync(actor)
            || (actor.IsRole(RoleCodes.Hod) && (actor.DepartmentId == null || actor.DepartmentId == paper.LeadDepartmentId));
        if (!allowed && actor.IsRole(RoleCodes.Teacher))
        {
            // * A teacher is allowed only while a current participant of the paper
            List<bool> participantRows = await _db.Database
                .SqlQuery<bool>($@"
                    SELECT CAST(CASE WHEN EXISTS (
                        SELECT 1 FROM dbo.PAPER_PARTICIPANT
                        WHERE paper_id = {paperId} AND teacher_user_id = {actor.UserId} AND left_at IS NULL
                    ) THEN 1 ELSE 0 END AS bit) AS Value")
                .ToListAsync();
            allowed = participantRows[0];
        }

        if (!allowed)
        {
            throw new ApiException(StatusCodes.Status403Forbidden, ErrorCodes.Forbidden, "You do not have access to this paper.");
        }

        // ORIGINAL LINQ (kept for reference)
        // var rows = await _db.PaperDeadlineExtensions.AsNoTracking()
        //     .Where(h => h.Assignment.PaperId == paperId)
        //     .OrderByDescending(h => h.ExtensionId)
        //     .Select(h => new { h.ExtensionId, h.PreviousDueAt, h.NewDueAt, h.Reason, h.ChangedByUser.FullName, h.DelegationId, h.ChangedAt })
        //     .ToListAsync();
        List<ExtensionRow> rows = await _db.Database
            .SqlQuery<ExtensionRow>($@"
                SELECT
                    h.extension_id AS ExtensionId,
                    h.previous_due_at AS PreviousDueAt,
                    h.new_due_at AS NewDueAt,
                    h.reason AS Reason,
                    u.full_name AS FullName,
                    h.delegation_id AS DelegationId,
                    h.changed_at AS ChangedAt
                FROM dbo.PAPER_DEADLINE_EXTENSION AS h
                INNER JOIN dbo.PAPER_ASSIGNMENT AS a ON a.assignment_id = h.assignment_id
                INNER JOIN dbo.APP_USER AS u ON u.user_id = h.changed_by_user_id
                WHERE a.paper_id = {paperId}
                ORDER BY h.extension_id DESC")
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

    // * A version that has just been submitted
    private class SubmittedVersionRow
    {
        public int PaperId { get; set; }

        public int RevisionNumber { get; set; }

        public string WorkflowStatus { get; set; } = null!;
    }

    // * A CLO mapping with the department that leads its course
    private class MappingDepartmentRow
    {
        public int MappingId { get; set; }

        public int LeadDepartmentId { get; set; }
    }

    // * The current assignment of a paper
    private class OpenAssignmentRow
    {
        public int AssignmentId { get; set; }

        public DateTime? DueAt { get; set; }

        public string WorkflowStatus { get; set; } = null!;
    }
}
