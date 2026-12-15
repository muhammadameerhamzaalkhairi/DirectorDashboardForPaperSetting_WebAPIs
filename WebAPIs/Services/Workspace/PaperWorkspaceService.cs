using System.Data;
using System.Data.Common;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using WebAPIs.Data;
using WebAPIs.Errors;
using WebAPIs.Models;
using WebAPIs.Models.Auth;
using WebAPIs.Models.Coverage;
using WebAPIs.Models.Workspace;
using WebAPIs.Services.Auth;
using WebAPIs.Services.Common;

namespace WebAPIs.Services.Workspace;

// * The paper workspace: drafts, versions, questions, marks, CLO mappings, ordered images and Trash/Restore
// ? Every change goes through the existing procedures, which enforce:
// ?   - only the latest, unfrozen draft of the current exam can change
// ?   - the row_version token must match (optimistic concurrency)
// ?   - the setter controls MAIN questions, order, Trash and images; other course teachers add EXTRA questions
// ?   - questions use the locked common topics and the HOD-confirmed CLOs
// ! Drafts and their images are visible only to the paper's teachers, the department's HOD,
// ! the Director and an active Acting Director (not Data Cell).
public class PaperWorkspaceService
{
    public const long MaxImageBytes = 5 * 1024 * 1024;
    private const string AttachmentFolder = "QuestionAttachments";

    // ? Procedure errors that can mean "someone else changed the draft": re-check the token when they occur
    private static readonly int[] StaleDraftErrors = { 51003, 51004, 51031 };

    private readonly BiitDbContext _db;
    private readonly FileStorageService _fileStorage;
    private readonly QuestionValidator _questionValidator;
    private readonly ILogger<PaperWorkspaceService> _logger;

    public PaperWorkspaceService(BiitDbContext db, FileStorageService fileStorage, QuestionValidator questionValidator, ILogger<PaperWorkspaceService> logger)
    {
        _db = db;
        _fileStorage = fileStorage;
        _questionValidator = questionValidator;
        _logger = logger;
    }

    // * The version being worked on, with its paper and exam
    private class VersionContext
    {
        public int PaperVersionId { get; set; }
        public int PaperId { get; set; }
        public int RevisionNumber { get; set; }
        public int LatestRevision { get; set; }
        public DateTime? FrozenAt { get; set; }
        public byte[] RowVersion { get; set; } = Array.Empty<byte>();
        public string? Instructions { get; set; }
        public decimal RequiredMarks { get; set; }
        public int DurationMinutes { get; set; }
        public string PaperStatus { get; set; } = "";
        public VwCourseExam Exam { get; set; } = new VwCourseExam();
        public bool IsSetter { get; set; }
        public bool IsContributor { get; set; }
        public bool IsEditable => FrozenAt == null && RevisionNumber == LatestRevision;
    }

    // * A paper version joined to its paper, for the access checks
    private class ContextVersionRow
    {
        public int PaperVersionId { get; set; }

        public int PaperId { get; set; }

        public int RevisionNumber { get; set; }

        public DateTime? FrozenAt { get; set; }

        public byte[] RowVersion { get; set; } = null!;

        public string? Instructions { get; set; }

        public decimal RequiredMarksSnapshot { get; set; }

        public int DurationMinutesSnapshot { get; set; }

        public string WorkflowStatus { get; set; } = null!;

        public int CourseExamId { get; set; }
    }

    // * Rows returned by the raw SQL of the read methods
    private class VersionListRow
    {
        public int PaperVersionId { get; set; }

        public int RevisionNumber { get; set; }

        public DateTime? FrozenAt { get; set; }

        public string RevisionReason { get; set; } = null!;

        public DateTime CreatedAt { get; set; }

        public string FullName { get; set; } = null!;

        public int? BasedOnVersionId { get; set; }
    }

    private class VersionSummaryRow
    {
        public int PaperVersionId { get; set; }

        public int? MainQuestionCount { get; set; }

        public decimal? AddedMarks { get; set; }
    }

    private class QuestionOwnerRow
    {
        public int QuestionId { get; set; }

        public int PaperId { get; set; }
    }

    // * The question a save replaces
    private class EditedItemRow
    {
        public string Placement { get; set; } = null!;

        public int QuestionId { get; set; }

        public int AuthorUserId { get; set; }
    }

    // * A question in the draft
    private class LiveItemRow
    {
        public string Placement { get; set; } = null!;

        public int QuestionVersionId { get; set; }
    }

    // * The token and frozen state of a version
    private class VersionTokenRow
    {
        public byte[] RowVersion { get; set; } = null!;

        public DateTime? FrozenAt { get; set; }
    }

    private class AttachmentFileRow
    {
        public string StorageKey { get; set; } = null!;

        public string MimeType { get; set; } = null!;

        public string OriginalName { get; set; } = null!;
    }

    private class ItemRow
    {
        public int PaperItemId { get; set; }

        public string Placement { get; set; } = null!;

        public int SortOrder { get; set; }

        public string? DisplayNumber { get; set; }

        public int QuestionVersionId { get; set; }

        public int QuestionId { get; set; }

        public int RevisionNumber { get; set; }

        public string PromptText { get; set; } = null!;

        public string Difficulty { get; set; } = null!;

        public int AuthorUserId { get; set; }

        public string AuthorName { get; set; } = null!;
    }

    private class PartRow
    {
        public int QuestionPartId { get; set; }

        public int QuestionVersionId { get; set; }

        public int? ParentPartId { get; set; }

        public string PartKind { get; set; } = null!;

        public string PartLabel { get; set; } = null!;

        public int PartOrder { get; set; }

        public string PartText { get; set; } = null!;

        public int? TopicId { get; set; }

        public string? TopicTitle { get; set; }

        public decimal? Marks { get; set; }

        public string? Difficulty { get; set; }
    }

    private class MappingRow
    {
        public int MappingId { get; set; }

        public int QuestionVersionId { get; set; }

        public int? QuestionPartId { get; set; }

        public int ExamCloId { get; set; }

        public string CloCode { get; set; } = null!;
    }

    private class AttachmentRow
    {
        public int AttachmentId { get; set; }

        public int QuestionVersionId { get; set; }

        public int? QuestionPartId { get; set; }

        public int DisplayOrder { get; set; }

        public string OriginalName { get; set; } = null!;

        public string MimeType { get; set; } = null!;
    }

    // ---------- Reading ----------

    public async Task<PaperWorkspaceResponse> GetWorkspaceAsync(ActorContext actor, int versionId)
    {
        VersionContext context = await LoadContextAsync(actor, versionId);
        await RequireReadAccessAsync(actor, context);

        PaperWorkspaceResponse response = new PaperWorkspaceResponse();
        response.PaperId = context.PaperId;
        response.PaperVersionId = context.PaperVersionId;
        response.RevisionNumber = context.RevisionNumber;
        response.PaperStatus = context.PaperStatus;
        response.CourseCode = context.Exam.CourseCode;
        response.CourseTitle = context.Exam.CourseTitle;
        response.ExamType = context.Exam.ExamType;
        response.Instructions = context.Instructions;
        response.Frozen = context.FrozenAt != null;
        response.IsEditable = context.IsEditable;
        response.IsSetter = context.IsSetter;
        response.IsContributor = context.IsContributor;
        response.RowVersion = Convert.ToBase64String(context.RowVersion);
        response.RequiredMarks = context.RequiredMarks;
        response.DurationMinutes = context.DurationMinutes;

        // * Locked common topics and confirmed CLOs: the only topics and outcomes questions may use
        // ORIGINAL LINQ (kept for reference)
        // response.CommonTopics = await _db.ExamCommonTopics.AsNoTracking()
        //     .Where(t => t.CourseExamId == context.Exam.CourseExamId)
        //     .OrderBy(t => t.Topic.SortOrder)
        //     .Select(t => new OutlineTopicResponse { TopicId = t.TopicId, TopicTitle = t.Topic.TopicTitle, ParentTopicId = t.Topic.ParentTopicId, WeekNumber = t.Topic.WeekNumber, SortOrder = t.Topic.SortOrder })
        //     .ToListAsync();
        response.CommonTopics = await _db.Database
            .SqlQuery<OutlineTopicResponse>($@"
                SELECT
                    e.topic_id AS TopicId,
                    t.topic_title AS TopicTitle,
                    t.parent_topic_id AS ParentTopicId,
                    t.week_number AS WeekNumber,
                    t.sort_order AS SortOrder
                FROM dbo.EXAM_COMMON_TOPIC AS e
                INNER JOIN dbo.TOPIC AS t ON t.topic_id = e.topic_id
                WHERE e.course_exam_id = {context.Exam.CourseExamId}
                ORDER BY t.sort_order")
            .ToListAsync();
        // ORIGINAL LINQ (kept for reference)
        // response.ExamClos = await _db.ExamClos.AsNoTracking()
        //     .Where(e => e.CourseExamId == context.Exam.CourseExamId)
        //     .OrderBy(e => e.Clo.CloCode)
        //     .Select(e => new ExamCloOption { ExamCloId = e.ExamCloId, CloCode = e.Clo.CloCode, CloStatement = e.Clo.CloStatement })
        //     .ToListAsync();
        response.ExamClos = await _db.Database
            .SqlQuery<ExamCloOption>($@"
                SELECT e.exam_clo_id AS ExamCloId, c.clo_code AS CloCode, c.clo_statement AS CloStatement
                FROM dbo.EXAM_CLO AS e
                INNER JOIN dbo.CLO AS c ON c.clo_id = e.clo_id
                WHERE e.course_exam_id = {context.Exam.CourseExamId}
                ORDER BY c.clo_code")
            .ToListAsync();

        List<WorkspaceItemResponse> items = await BuildItemsAsync(actor, context, includeTrash: false);
        response.MainItems = items.Where(i => i.Placement == Placements.Main).OrderBy(i => i.SortOrder).ToList();
        response.ExtraItems = items.Where(i => i.Placement == Placements.Extra).OrderBy(i => i.SortOrder).ToList();
        response.MainQuestionCount = response.MainItems.Count;
        response.MainMarks = response.MainItems.Sum(i => i.Marks);
        response.MarksMatch = response.MainMarks == response.RequiredMarks;
        // ORIGINAL LINQ (kept for reference)
        // response.TrashCount = await _db.PaperItems.AsNoTracking().CountAsync(i => i.PaperVersionId == versionId && i.Placement == Placements.Trash);
        List<int> trashCounts = await _db.Database
            .SqlQuery<int>($@"SELECT COUNT(*) AS Value FROM dbo.PAPER_ITEM WHERE paper_version_id = {versionId} AND placement = N'TRASH'")
            .ToListAsync();
        response.TrashCount = trashCounts[0];
        response.AssignmentsAvailable = await AssignmentsAvailableAsync();
        if (response.AssignmentsAvailable)
        {
            // ? Open positions belong to the draft; a frozen version has none
            if (context.IsEditable)
            {
                response.Assignments = await GetOpenAssignmentsAsync(actor, context.PaperId);
                if (context.IsSetter)
                {
                    response.AssignableTeachers = await GetAssignableTeachersAsync(actor, context.PaperId);
                }
            }
        }

        return response;
    }

    public async Task<List<TrashItemResponse>> GetTrashAsync(ActorContext actor, int versionId)
    {
        VersionContext context = await LoadContextAsync(actor, versionId);
        await RequireReadAccessAsync(actor, context);

        // ORIGINAL LINQ (kept for reference)
        // return await _db.DraftItemTrashes.AsNoTracking()
        //     .Where(t => t.PaperItem.PaperVersionId == versionId)
        //     .OrderByDescending(t => t.RemovedAt)
        //     .Select(t => new TrashItemResponse
        //     {
        //         PaperItemId = t.PaperItemId,
        //         Prompt = t.PaperItem.QuestionVersion.PromptText,
        //         OriginalPlacement = t.OriginalPlacement,
        //         RemovedAtUtc = DateTime.SpecifyKind(t.RemovedAt, DateTimeKind.Utc),
        //         RemovedBy = t.RemovedByUser.FullName
        //     })
        //     .ToListAsync();
        List<TrashItemResponse> trash = await _db.Database
            .SqlQuery<TrashItemResponse>($@"
                SELECT
                    d.paper_item_id AS PaperItemId,
                    q.prompt_text AS Prompt,
                    d.original_placement AS OriginalPlacement,
                    d.removed_at AS RemovedAtUtc,
                    u.full_name AS RemovedBy
                FROM dbo.DRAFT_ITEM_TRASH AS d
                INNER JOIN dbo.PAPER_ITEM AS i ON i.paper_item_id = d.paper_item_id
                INNER JOIN dbo.QUESTION_VERSION AS q ON q.question_version_id = i.question_version_id
                INNER JOIN dbo.APP_USER AS u ON u.user_id = d.removed_by_user_id
                WHERE i.paper_version_id = {versionId}
                ORDER BY d.removed_at DESC")
            .ToListAsync();

        // * The database stores UTC; mark it so the JSON ends with Z
        foreach (TrashItemResponse item in trash)
        {
            item.RemovedAtUtc = DateTime.SpecifyKind(item.RemovedAtUtc, DateTimeKind.Utc);
        }

        return trash;
    }

    public async Task<List<PaperVersionListItem>> GetVersionsAsync(ActorContext actor, int paperId)
    {
        // ORIGINAL LINQ (kept for reference)
        // int? latestVersionId = await _db.PaperVersions.AsNoTracking()
        //     .Where(v => v.PaperId == paperId)
        //     .OrderByDescending(v => v.RevisionNumber)
        //     .Select(v => (int?)v.PaperVersionId)
        //     .FirstOrDefaultAsync();
        List<int> latestRows = await _db.Database
            .SqlQuery<int>($@"
                SELECT TOP (1) paper_version_id AS Value
                FROM dbo.PAPER_VERSION
                WHERE paper_id = {paperId}
                ORDER BY revision_number DESC")
            .ToListAsync();
        int? latestVersionId = latestRows.Count > 0 ? latestRows[0] : null;
        if (latestVersionId == null)
        {
            throw new ApiException(StatusCodes.Status404NotFound, ErrorCodes.NotFound, "This paper has no draft yet.");
        }

        VersionContext context = await LoadContextAsync(actor, latestVersionId.Value);
        await RequireReadAccessAsync(actor, context);

        // ORIGINAL LINQ (kept for reference)
        // var versions = await _db.PaperVersions.AsNoTracking()
        //     .Where(v => v.PaperId == paperId)
        //     .OrderByDescending(v => v.RevisionNumber)
        //     .Select(v => new { v.PaperVersionId, v.RevisionNumber, v.FrozenAt, v.RevisionReason, v.CreatedAt, v.CreatedByUser.FullName, v.BasedOnVersionId })
        //     .ToListAsync();
        List<VersionListRow> versions = await _db.Database
            .SqlQuery<VersionListRow>($@"
                SELECT
                    v.paper_version_id AS PaperVersionId,
                    v.revision_number AS RevisionNumber,
                    v.frozen_at AS FrozenAt,
                    v.revision_reason AS RevisionReason,
                    v.created_at AS CreatedAt,
                    u.full_name AS FullName,
                    v.based_on_version_id AS BasedOnVersionId
                FROM dbo.PAPER_VERSION AS v
                INNER JOIN dbo.APP_USER AS u ON u.user_id = v.created_by_user_id
                WHERE v.paper_id = {paperId}
                ORDER BY v.revision_number DESC")
            .ToListAsync();
        List<int> ids = versions.Select(v => v.PaperVersionId).ToList();
        // ORIGINAL LINQ (kept for reference)
        // var summaries = await _db.VwPaperVersionSummaries.AsNoTracking()
        //     .Where(s => ids.Contains(s.PaperVersionId))
        //     .Select(s => new { s.PaperVersionId, s.MainQuestionCount, s.AddedMarks })
        //     .ToListAsync();
        string idsJson = JsonSerializer.Serialize(ids);
        List<VersionSummaryRow> summaries = await _db.Database
            .SqlQuery<VersionSummaryRow>($@"
                SELECT paper_version_id AS PaperVersionId, main_question_count AS MainQuestionCount, added_marks AS AddedMarks
                FROM dbo.vw_PaperVersionSummary
                WHERE paper_version_id IN (SELECT CAST(value AS int) FROM OPENJSON({idsJson}))")
            .ToListAsync();

        List<PaperVersionListItem> list = new List<PaperVersionListItem>();
        foreach (VersionListRow version in versions)
        {
            VersionSummaryRow? summary = summaries.FirstOrDefault(s => s.PaperVersionId == version.PaperVersionId);
            list.Add(new PaperVersionListItem
            {
                PaperVersionId = version.PaperVersionId,
                RevisionNumber = version.RevisionNumber,
                Frozen = version.FrozenAt != null,
                RevisionReason = version.RevisionReason,
                CreatedAtUtc = DateTime.SpecifyKind(version.CreatedAt, DateTimeKind.Utc),
                CreatedBy = version.FullName,
                BasedOnVersionId = version.BasedOnVersionId,
                MainQuestionCount = summary?.MainQuestionCount ?? 0,
                MainMarks = summary?.AddedMarks ?? 0
            });
        }

        return list;
    }

    // * Every saved revision of one question
    public async Task<List<QuestionRevisionResponse>> GetQuestionHistoryAsync(ActorContext actor, int questionVersionId)
    {
        // ORIGINAL LINQ (kept for reference)
        // var question = await _db.QuestionVersions.AsNoTracking()
        //     .Where(v => v.QuestionVersionId == questionVersionId)
        //     .Select(v => new { v.QuestionId, v.Question.PaperId })
        //     .FirstOrDefaultAsync();
        List<QuestionOwnerRow> questionRows = await _db.Database
            .SqlQuery<QuestionOwnerRow>($@"
                SELECT TOP (1) v.question_id AS QuestionId, q.paper_id AS PaperId
                FROM dbo.QUESTION_VERSION AS v
                INNER JOIN dbo.QUESTION AS q ON q.question_id = v.question_id
                WHERE v.question_version_id = {questionVersionId}")
            .ToListAsync();
        QuestionOwnerRow? question = questionRows.Count > 0 ? questionRows[0] : null;
        if (question == null)
        {
            throw new ApiException(StatusCodes.Status404NotFound, ErrorCodes.NotFound, "Question not found.");
        }

        // ORIGINAL LINQ (kept for reference)
        // int latestVersionId = await _db.PaperVersions.AsNoTracking()
        //     .Where(v => v.PaperId == question.PaperId)
        //     .OrderByDescending(v => v.RevisionNumber)
        //     .Select(v => v.PaperVersionId)
        //     .FirstAsync();
        List<int> latestRows = await _db.Database
            .SqlQuery<int>($@"
                SELECT TOP (1) paper_version_id AS Value
                FROM dbo.PAPER_VERSION
                WHERE paper_id = {question.PaperId}
                ORDER BY revision_number DESC")
            .ToListAsync();
        int latestVersionId = latestRows.First();
        VersionContext context = await LoadContextAsync(actor, latestVersionId);
        await RequireReadAccessAsync(actor, context);

        // ORIGINAL LINQ (kept for reference)
        // return await _db.QuestionVersions.AsNoTracking()
        //     .Where(v => v.QuestionId == question.QuestionId)
        //     .OrderByDescending(v => v.RevisionNumber)
        //     .Select(v => new QuestionRevisionResponse
        //     {
        //         QuestionVersionId = v.QuestionVersionId,
        //         RevisionNumber = v.RevisionNumber,
        //         Prompt = v.PromptText,
        //         Difficulty = v.Difficulty,
        //         CreatedAtUtc = DateTime.SpecifyKind(v.CreatedAt, DateTimeKind.Utc),
        //         CreatedBy = v.CreatedByUser.FullName
        //     })
        //     .ToListAsync();
        List<QuestionRevisionResponse> history = await _db.Database
            .SqlQuery<QuestionRevisionResponse>($@"
                SELECT
                    v.question_version_id AS QuestionVersionId,
                    v.revision_number AS RevisionNumber,
                    v.prompt_text AS Prompt,
                    v.difficulty AS Difficulty,
                    v.created_at AS CreatedAtUtc,
                    u.full_name AS CreatedBy
                FROM dbo.QUESTION_VERSION AS v
                INNER JOIN dbo.APP_USER AS u ON u.user_id = v.created_by_user_id
                WHERE v.question_id = {question.QuestionId}
                ORDER BY v.revision_number DESC")
            .ToListAsync();
        foreach (QuestionRevisionResponse revision in history)
        {
            revision.CreatedAtUtc = DateTime.SpecifyKind(revision.CreatedAtUtc, DateTimeKind.Utc);
        }

        return history;
    }

    // ---------- Questions ----------

    // * Add a question (paperItemId null) or save a new revision of an existing one
    public async Task<DraftChangeResponse> SaveQuestionAsync(ActorContext actor, int versionId, int? paperItemId, SaveQuestionRequest request)
    {
        VersionContext context = await LoadContextAsync(actor, versionId);
        RequireTeacherRole(actor);
        if (!context.IsContributor)
        {
            throw new ApiException(StatusCodes.Status403Forbidden, ErrorCodes.Forbidden, "Only teachers of this course can add questions to the paper.");
        }

        RequireEditable(context, request.ExpectedRowVersion);

        string placement = request.Placement;
        if (request.QuestionAssignmentId != null)
        {
            // ! Only the assigned teacher fills an open position; it always goes into the Full Paper
            await RequireAssignmentsAsync();
            // ORIGINAL LINQ (kept for reference)
            // bool mine = await _db.QuestionAssignments.AsNoTracking().AnyAsync(a => a.QuestionAssignmentId == request.QuestionAssignmentId
            //     && a.PaperId == context.PaperId && a.AssignedToUserId == actor.UserId && a.QuestionId == null && a.CancelledAt == null);
            List<bool> mineRows = await _db.Database
                .SqlQuery<bool>($@"
                    SELECT CAST(CASE WHEN EXISTS (
                        SELECT 1 FROM dbo.QUESTION_ASSIGNMENT
                        WHERE question_assignment_id = {request.QuestionAssignmentId} AND paper_id = {context.PaperId}
                            AND assigned_to_user_id = {actor.UserId} AND question_id IS NULL AND cancelled_at IS NULL
                    ) THEN 1 ELSE 0 END AS bit) AS Value")
                .ToListAsync();
            bool mine = mineRows[0];
            if (paperItemId != null || !mine)
            {
                throw new ApiException(StatusCodes.Status403Forbidden, ErrorCodes.Forbidden, "This question is not assigned to you.");
            }

            placement = Placements.Main;
        }
        else if (paperItemId == null)
        {
            // ! Contributors add EXTRA questions; only the setter adds MAIN questions
            if (placement == Placements.Main && !context.IsSetter)
            {
                throw new ApiException(StatusCodes.Status403Forbidden, ErrorCodes.Forbidden, "Only the setter adds MAIN questions. Add it as EXTRA instead.");
            }
        }
        else
        {
            // ORIGINAL LINQ (kept for reference)
            // var item = await _db.PaperItems.AsNoTracking()
            //     .Where(i => i.PaperItemId == paperItemId && i.PaperVersionId == versionId)
            //     .Select(i => new { i.Placement, i.QuestionVersion.QuestionId, i.QuestionVersion.Question.AuthorUserId })
            //     .FirstOrDefaultAsync();
            List<EditedItemRow> editedRows = await _db.Database
                .SqlQuery<EditedItemRow>($@"
                    SELECT TOP (1) i.placement AS Placement, v.question_id AS QuestionId, q.author_user_id AS AuthorUserId
                    FROM dbo.PAPER_ITEM AS i
                    INNER JOIN dbo.QUESTION_VERSION AS v ON v.question_version_id = i.question_version_id
                    INNER JOIN dbo.QUESTION AS q ON q.question_id = v.question_id
                    WHERE i.paper_item_id = {paperItemId} AND i.paper_version_id = {versionId}")
                .ToListAsync();
            EditedItemRow? item = editedRows.Count > 0 ? editedRows[0] : null;
            if (item == null || item.Placement == Placements.Trash)
            {
                throw new ApiException(StatusCodes.Status404NotFound, ErrorCodes.NotFound, "Question not found in this draft.");
            }

            // ! The setter edits any question; a contributor edits their own EXTRA questions
            // ! and a question that was assigned to them
            bool ownExtra = item.AuthorUserId == actor.UserId && item.Placement == Placements.Extra;
            if (!context.IsSetter && !ownExtra && !(await GetAssignedQuestionIdsAsync(actor, context.PaperId)).Contains(item.QuestionId))
            {
                throw new ApiException(StatusCodes.Status403Forbidden, ErrorCodes.Forbidden, "You can edit only your own EXTRA questions and questions assigned to you.");
            }

            placement = item.Placement;
        }

        await ValidateQuestionAsync(context, request);

        string partsJson = JsonSerializer.Serialize(QuestionValidator.ToProcedureParts(request.Parts));
        string mappingsJson = JsonSerializer.Serialize(QuestionValidator.ToProcedureMappings(request.CloMappings));

        List<SqlParameter> parameters = new List<SqlParameter>
        {
            new SqlParameter("@ActorId", SqlDbType.Int) { Value = actor.UserId },
            new SqlParameter("@VersionId", SqlDbType.Int) { Value = versionId },
            new SqlParameter("@ExpectedRowVersion", SqlDbType.Binary, 8) { Value = ParseRowVersion(request.ExpectedRowVersion) },
            new SqlParameter("@Prompt", SqlDbType.NVarChar, -1) { Value = request.Prompt },
            new SqlParameter("@Difficulty", SqlDbType.NVarChar, 40) { Value = request.Difficulty },
            new SqlParameter("@PartsJson", SqlDbType.NVarChar, -1) { Value = partsJson },
            new SqlParameter("@CloMappingsJson", SqlDbType.NVarChar, -1) { Value = mappingsJson },
            new SqlParameter("@PaperItemId", SqlDbType.Int) { Value = (object?)paperItemId ?? DBNull.Value },
            new SqlParameter("@Placement", SqlDbType.NVarChar, 40) { Value = placement }
        };
        // ? Passed only when used, so saving still works on a database without assignments
        if (request.QuestionAssignmentId != null)
        {
            parameters.Add(new SqlParameter("@QuestionAssignmentId", SqlDbType.Int) { Value = request.QuestionAssignmentId });
        }

        Dictionary<string, object?> row = await RunDraftProcedureAsync(context, request.ExpectedRowVersion, "dbo.usp_SaveQuestion", parameters.ToArray());

        DraftChangeResponse response = ToChangeResponse(versionId, row);
        _logger.LogInformation("User {UserId} saved question version {QuestionVersionId} (item {PaperItemId}) in paper version {VersionId}",
            actor.UserId, response.QuestionVersionId, response.PaperItemId, versionId);
        return response;
    }

    // * Part and mapping rules checked before the procedure, so mistakes return readable 400s
    private async Task ValidateQuestionAsync(VersionContext context, SaveQuestionRequest request)
    {
        List<string> problems = await _questionValidator.ValidateAsync(context.Exam.CourseExamId, request.Parts, request.CloMappings);
        if (problems.Count > 0)
        {
            Dictionary<string, string[]> errors = new Dictionary<string, string[]> { ["Question"] = problems.ToArray() };
            throw new ApiException(StatusCodes.Status400BadRequest, ErrorCodes.ValidationFailed, "The question needs correction.", errors);
        }
    }

    // ---------- Question assignments ----------

    // * The setter assigns a new Full Paper position (assignmentId null) or changes its teacher
    public async Task<DraftChangeResponse> AssignQuestionAsync(ActorContext actor, int versionId, int? assignmentId, AssignQuestionRequest request)
    {
        VersionContext context = await LoadSetterContextAsync(actor, versionId, request.ExpectedRowVersion);
        await RequireAssignmentsAsync();
        if (assignmentId != null)
        {
            await RequireOpenAssignmentAsync(context.PaperId, assignmentId.Value);
        }

        List<AssignableTeacherResponse> teachers = await GetAssignableTeachersAsync(actor, context.PaperId);
        if (!teachers.Any(t => t.UserId == request.TeacherUserId))
        {
            throw new ApiException(StatusCodes.Status400BadRequest, ErrorCodes.ValidationFailed, "Choose another teacher of this course.");
        }

        Dictionary<string, object?> row = await RunDraftProcedureAsync(context, request.ExpectedRowVersion, "dbo.usp_AssignQuestion",
            new SqlParameter("@ActorId", SqlDbType.Int) { Value = actor.UserId },
            new SqlParameter("@VersionId", SqlDbType.Int) { Value = versionId },
            new SqlParameter("@ExpectedRowVersion", SqlDbType.Binary, 8) { Value = ParseRowVersion(request.ExpectedRowVersion) },
            new SqlParameter("@TeacherUserId", SqlDbType.Int) { Value = request.TeacherUserId },
            new SqlParameter("@QuestionAssignmentId", SqlDbType.Int) { Value = (object?)assignmentId ?? DBNull.Value });
        DraftChangeResponse response = ToChangeResponse(versionId, row);
        response.QuestionAssignmentId = Convert.ToInt32(row["question_assignment_id"]);
        _logger.LogInformation("Setter {UserId} assigned question position {AssignmentId} to user {TeacherId} in paper version {VersionId}",
            actor.UserId, response.QuestionAssignmentId, request.TeacherUserId, versionId);
        return response;
    }

    // * The setter removes a position that has not been written yet
    public async Task<DraftChangeResponse> CancelAssignmentAsync(ActorContext actor, int versionId, int assignmentId, string expectedRowVersion)
    {
        VersionContext context = await LoadSetterContextAsync(actor, versionId, expectedRowVersion);
        await RequireAssignmentsAsync();
        await RequireOpenAssignmentAsync(context.PaperId, assignmentId);
        Dictionary<string, object?> row = await RunDraftProcedureAsync(context, expectedRowVersion, "dbo.usp_CancelQuestionAssignment",
            new SqlParameter("@ActorId", SqlDbType.Int) { Value = actor.UserId },
            new SqlParameter("@VersionId", SqlDbType.Int) { Value = versionId },
            new SqlParameter("@ExpectedRowVersion", SqlDbType.Binary, 8) { Value = ParseRowVersion(expectedRowVersion) },
            new SqlParameter("@QuestionAssignmentId", SqlDbType.Int) { Value = assignmentId });
        DraftChangeResponse response = ToChangeResponse(versionId, row);
        response.QuestionAssignmentId = assignmentId;
        return response;
    }

    // * False on a database where Database/002_QuestionAssignment.sql has not been run
    public async Task<bool> AssignmentsAvailableAsync()
    {
        int found = await _db.Database
            .SqlQuery<int>($"SELECT CASE WHEN OBJECT_ID('dbo.QUESTION_ASSIGNMENT','U') IS NULL THEN 0 ELSE 1 END AS Value")
            .SingleAsync();
        return found == 1;
    }

    // * Positions still waiting for their question, in paper order
    public async Task<List<QuestionAssignmentResponse>> GetOpenAssignmentsAsync(ActorContext actor, int paperId)
    {
        // ORIGINAL LINQ (kept for reference)
        // return await _db.QuestionAssignments.AsNoTracking()
        //     .Where(a => a.PaperId == paperId && a.QuestionId == null && a.CancelledAt == null)
        //     .OrderBy(a => a.SortOrder)
        //     .Select(a => new QuestionAssignmentResponse
        //     {
        //         QuestionAssignmentId = a.QuestionAssignmentId,
        //         SortOrder = a.SortOrder,
        //         TeacherUserId = a.AssignedToUserId,
        //         TeacherName = a.AssignedToUser.FullName,
        //         IsMine = a.AssignedToUserId == actor.UserId
        //     })
        //     .ToListAsync();
        return await _db.Database
            .SqlQuery<QuestionAssignmentResponse>($@"
                SELECT
                    a.question_assignment_id AS QuestionAssignmentId,
                    a.sort_order AS SortOrder,
                    a.assigned_to_user_id AS TeacherUserId,
                    u.full_name AS TeacherName,
                    CAST(CASE WHEN a.assigned_to_user_id = {actor.UserId} THEN 1 ELSE 0 END AS bit) AS IsMine
                FROM dbo.QUESTION_ASSIGNMENT AS a
                INNER JOIN dbo.APP_USER AS u ON u.user_id = a.assigned_to_user_id
                WHERE a.paper_id = {paperId} AND a.question_id IS NULL AND a.cancelled_at IS NULL
                ORDER BY a.sort_order")
            .ToListAsync();
    }

    private async Task<List<AssignableTeacherResponse>> GetAssignableTeachersAsync(ActorContext actor, int paperId)
    {
        // ORIGINAL LINQ (kept for reference)
        // return await _db.PaperParticipants.AsNoTracking()
        //     .Where(p => p.PaperId == paperId && p.LeftAt == null && p.TeacherUserId != actor.UserId)
        //     .OrderBy(p => p.TeacherUser.FullName)
        //     .Select(p => new AssignableTeacherResponse { UserId = p.TeacherUserId, FullName = p.TeacherUser.FullName })
        //     .ToListAsync();
        return await _db.Database
            .SqlQuery<AssignableTeacherResponse>($@"
                SELECT p.teacher_user_id AS UserId, u.full_name AS FullName
                FROM dbo.PAPER_PARTICIPANT AS p
                INNER JOIN dbo.APP_USER AS u ON u.user_id = p.teacher_user_id
                WHERE p.paper_id = {paperId} AND p.left_at IS NULL AND p.teacher_user_id <> {actor.UserId}
                ORDER BY u.full_name")
            .ToListAsync();
    }

    // * Questions of this paper that were assigned to the signed-in teacher
    private async Task<HashSet<int>> GetAssignedQuestionIdsAsync(ActorContext actor, int paperId)
    {
        if (!await AssignmentsAvailableAsync())
        {
            return new HashSet<int>();
        }

        // ORIGINAL LINQ (kept for reference)
        // List<int> ids = await _db.QuestionAssignments.AsNoTracking()
        //     .Where(a => a.PaperId == paperId && a.AssignedToUserId == actor.UserId && a.QuestionId != null && a.CancelledAt == null)
        //     .Select(a => a.QuestionId!.Value)
        //     .ToListAsync();
        List<int> ids = await _db.Database
            .SqlQuery<int>($@"
                SELECT question_id AS Value
                FROM dbo.QUESTION_ASSIGNMENT
                WHERE paper_id = {paperId} AND assigned_to_user_id = {actor.UserId}
                    AND question_id IS NOT NULL AND cancelled_at IS NULL")
            .ToListAsync();
        return ids.ToHashSet();
    }

    private async Task RequireAssignmentsAsync()
    {
        if (!await AssignmentsAvailableAsync())
        {
            throw new ApiException(StatusCodes.Status409Conflict, ErrorCodes.Conflict, "Assigning questions is not set up on this database yet.");
        }
    }

    private async Task RequireOpenAssignmentAsync(int paperId, int assignmentId)
    {
        // ORIGINAL LINQ (kept for reference)
        // bool open = await _db.QuestionAssignments.AsNoTracking()
        //     .AnyAsync(a => a.QuestionAssignmentId == assignmentId && a.PaperId == paperId && a.QuestionId == null && a.CancelledAt == null);
        List<bool> openRows = await _db.Database
            .SqlQuery<bool>($@"
                SELECT CAST(CASE WHEN EXISTS (
                    SELECT 1 FROM dbo.QUESTION_ASSIGNMENT
                    WHERE question_assignment_id = {assignmentId} AND paper_id = {paperId}
                        AND question_id IS NULL AND cancelled_at IS NULL
                ) THEN 1 ELSE 0 END AS bit) AS Value")
            .ToListAsync();
        bool open = openRows[0];
        if (!open)
        {
            throw new ApiException(StatusCodes.Status404NotFound, ErrorCodes.NotFound, "This assignment is already closed.");
        }
    }

    // ---------- Setter-only changes ----------

    public async Task<DraftChangeResponse> SaveInstructionsAsync(ActorContext actor, int versionId, SaveInstructionsRequest request)
    {
        VersionContext context = await LoadSetterContextAsync(actor, versionId, request.ExpectedRowVersion);
        Dictionary<string, object?> row = await RunDraftProcedureAsync(context, request.ExpectedRowVersion, "dbo.usp_SavePaperInstructions",
            new SqlParameter("@ActorId", SqlDbType.Int) { Value = actor.UserId },
            new SqlParameter("@VersionId", SqlDbType.Int) { Value = versionId },
            new SqlParameter("@ExpectedRowVersion", SqlDbType.Binary, 8) { Value = ParseRowVersion(request.ExpectedRowVersion) },
            new SqlParameter("@Instructions", SqlDbType.NVarChar, -1) { Value = (object?)request.Instructions ?? DBNull.Value });
        return ToChangeResponse(versionId, row);
    }

    public async Task<DraftChangeResponse> MoveItemAsync(ActorContext actor, int versionId, int paperItemId, MoveItemRequest request)
    {
        VersionContext context = await LoadSetterContextAsync(actor, versionId, request.ExpectedRowVersion);
        await RequireLiveItemAsync(versionId, paperItemId);
        Dictionary<string, object?> row = await RunDraftProcedureAsync(context, request.ExpectedRowVersion, "dbo.usp_MovePaperItem",
            new SqlParameter("@ActorId", SqlDbType.Int) { Value = actor.UserId },
            new SqlParameter("@VersionId", SqlDbType.Int) { Value = versionId },
            new SqlParameter("@ExpectedRowVersion", SqlDbType.Binary, 8) { Value = ParseRowVersion(request.ExpectedRowVersion) },
            new SqlParameter("@PaperItemId", SqlDbType.Int) { Value = paperItemId },
            new SqlParameter("@Placement", SqlDbType.NVarChar, 40) { Value = request.Placement });
        return ToChangeResponse(versionId, row, paperItemId);
    }

    // * Drag-and-drop order: every item of the tab exactly once
    public async Task<DraftChangeResponse> ReorderItemsAsync(ActorContext actor, int versionId, ReorderItemsRequest request)
    {
        VersionContext context = await LoadSetterContextAsync(actor, versionId, request.ExpectedRowVersion);
        // ORIGINAL LINQ (kept for reference)
        // List<int> tabItems = await _db.PaperItems.AsNoTracking()
        //     .Where(i => i.PaperVersionId == versionId && i.Placement == request.Placement)
        //     .Select(i => i.PaperItemId)
        //     .ToListAsync();
        List<int> tabItems = await _db.Database
            .SqlQuery<int>($@"
                SELECT paper_item_id AS Value
                FROM dbo.PAPER_ITEM
                WHERE paper_version_id = {versionId} AND placement = {request.Placement}")
            .ToListAsync();
        if (request.PaperItemIds.Count != request.PaperItemIds.Distinct().Count() || !tabItems.OrderBy(i => i).SequenceEqual(request.PaperItemIds.OrderBy(i => i)))
        {
            throw new ApiException(StatusCodes.Status400BadRequest, ErrorCodes.ValidationFailed, $"List every {request.Placement} item exactly once.");
        }

        Dictionary<string, object?> row = await RunDraftProcedureAsync(context, request.ExpectedRowVersion, "dbo.usp_ReorderPaperItems",
            new SqlParameter("@ActorId", SqlDbType.Int) { Value = actor.UserId },
            new SqlParameter("@VersionId", SqlDbType.Int) { Value = versionId },
            new SqlParameter("@ExpectedRowVersion", SqlDbType.Binary, 8) { Value = ParseRowVersion(request.ExpectedRowVersion) },
            new SqlParameter("@Placement", SqlDbType.NVarChar, 40) { Value = request.Placement },
            new SqlParameter("@OrderJson", SqlDbType.NVarChar, -1) { Value = JsonSerializer.Serialize(request.PaperItemIds) });
        return ToChangeResponse(versionId, row);
    }

    // * Trash keeps the item in the draft so it can be restored to where it was
    public async Task<DraftChangeResponse> SetTrashAsync(ActorContext actor, int versionId, int paperItemId, bool restore, string expectedRowVersion)
    {
        VersionContext context = await LoadSetterContextAsync(actor, versionId, expectedRowVersion);
        // ORIGINAL LINQ (kept for reference)
        // string? placement = await _db.PaperItems.AsNoTracking()
        //     .Where(i => i.PaperItemId == paperItemId && i.PaperVersionId == versionId)
        //     .Select(i => i.Placement)
        //     .FirstOrDefaultAsync();
        List<string> placementRows = await _db.Database
            .SqlQuery<string>($@"
                SELECT TOP (1) placement AS Value
                FROM dbo.PAPER_ITEM
                WHERE paper_item_id = {paperItemId} AND paper_version_id = {versionId}")
            .ToListAsync();
        string? placement = placementRows.Count > 0 ? placementRows[0] : null;
        if (placement == null)
        {
            throw new ApiException(StatusCodes.Status404NotFound, ErrorCodes.NotFound, "Question not found in this draft.");
        }

        if (restore && placement != Placements.Trash)
        {
            throw new ApiException(StatusCodes.Status409Conflict, ErrorCodes.Conflict, "This question is not in Trash.");
        }

        if (!restore && placement == Placements.Trash)
        {
            throw new ApiException(StatusCodes.Status409Conflict, ErrorCodes.Conflict, "This question is already in Trash.");
        }

        Dictionary<string, object?> row = await RunDraftProcedureAsync(context, expectedRowVersion, "dbo.usp_SetQuestionTrash",
            new SqlParameter("@ActorId", SqlDbType.Int) { Value = actor.UserId },
            new SqlParameter("@VersionId", SqlDbType.Int) { Value = versionId },
            new SqlParameter("@ExpectedRowVersion", SqlDbType.Binary, 8) { Value = ParseRowVersion(expectedRowVersion) },
            new SqlParameter("@ItemId", SqlDbType.Int) { Value = paperItemId },
            new SqlParameter("@Restore", SqlDbType.Bit) { Value = restore });
        _logger.LogInformation("Setter {UserId} {Action} item {ItemId} in paper version {VersionId}", actor.UserId, restore ? "restored" : "trashed", paperItemId, versionId);
        return ToChangeResponse(versionId, row, paperItemId);
    }

    // ---------- Images ----------

    // * Upload an image for a question (or one of its parts) at the end of its image order or at a chosen position
    public async Task<DraftChangeResponse> AddAttachmentAsync(ActorContext actor, int versionId, int paperItemId, IFormFile? file, string expectedRowVersion, int? partKey, int? displayOrder)
    {
        VersionContext context = await LoadSetterContextAsync(actor, versionId, expectedRowVersion);
        int questionVersionId = await RequireLiveItemAsync(versionId, paperItemId);

        int? partId = null;
        if (partKey != null)
        {
            // ORIGINAL LINQ (kept for reference)
            // partId = await _db.QuestionParts.AsNoTracking()
            //     .Where(p => p.QuestionVersionId == questionVersionId && p.PartOrder == partKey)
            //     .Select(p => (int?)p.QuestionPartId)
            //     .FirstOrDefaultAsync();
            List<int> partRows = await _db.Database
                .SqlQuery<int>($@"
                    SELECT TOP (1) question_part_id AS Value
                    FROM dbo.QUESTION_PART
                    WHERE question_version_id = {questionVersionId} AND part_order = {partKey}")
                .ToListAsync();
            partId = partRows.Count > 0 ? partRows[0] : null;
            if (partId == null)
            {
                throw new ApiException(StatusCodes.Status400BadRequest, ErrorCodes.ValidationFailed, $"The question has no part with key {partKey}.");
            }
        }

        if (file == null || file.Length == 0)
        {
            throw new ApiException(StatusCodes.Status400BadRequest, ErrorCodes.ValidationFailed, "Choose an image to attach.");
        }

        if (file.Length > MaxImageBytes)
        {
            throw new ApiException(StatusCodes.Status400BadRequest, ErrorCodes.ValidationFailed, "Question images must be 5 MB or smaller.");
        }

        using MemoryStream buffer = new MemoryStream();
        await file.CopyToAsync(buffer);
        byte[] bytes = buffer.ToArray();
        (string MimeType, string Extension)? imageType = ImageTypeDetector.Detect(bytes);
        if (imageType == null)
        {
            throw new ApiException(StatusCodes.Status400BadRequest, ErrorCodes.ValidationFailed, "Attach a PNG, JPEG or WebP image.");
        }

        // ORIGINAL LINQ (kept for reference)
        // int order = displayOrder ?? (await _db.QuestionAttachments.AsNoTracking()
        //     .Where(a => a.QuestionVersionId == questionVersionId)
        //     .Select(a => (int?)a.DisplayOrder)
        //     .MaxAsync() ?? 0) + 1;
        int order;
        if (displayOrder != null)
        {
            order = displayOrder.Value;
        }
        else
        {
            List<int?> highest = await _db.Database
                .SqlQuery<int?>($@"
                    SELECT MAX(display_order) AS Value
                    FROM dbo.QUESTION_ATTACHMENT
                    WHERE question_version_id = {questionVersionId}")
                .ToListAsync();
            order = (highest[0] ?? 0) + 1;
        }
        if (order < 1)
        {
            throw new ApiException(StatusCodes.Status400BadRequest, ErrorCodes.ValidationFailed, "displayOrder must be 1 or more.");
        }

        string storageKey = await _fileStorage.SaveAsync(AttachmentFolder, imageType.Value.Extension, bytes);
        try
        {
            string originalName = Path.GetFileName(file.FileName);
            Dictionary<string, object?> row = await RunDraftProcedureAsync(context, expectedRowVersion, "dbo.usp_AttachDraftFile",
                new SqlParameter("@ActorId", SqlDbType.Int) { Value = actor.UserId },
                new SqlParameter("@VersionId", SqlDbType.Int) { Value = versionId },
                new SqlParameter("@ExpectedRowVersion", SqlDbType.Binary, 8) { Value = ParseRowVersion(expectedRowVersion) },
                new SqlParameter("@QuestionVersionId", SqlDbType.Int) { Value = questionVersionId },
                new SqlParameter("@PartId", SqlDbType.Int) { Value = (object?)partId ?? DBNull.Value },
                new SqlParameter("@DisplayOrder", SqlDbType.Int) { Value = order },
                new SqlParameter("@StorageKey", SqlDbType.NVarChar, 256) { Value = storageKey },
                new SqlParameter("@OriginalName", SqlDbType.NVarChar, 256) { Value = originalName.Length > 256 ? originalName.Substring(0, 256) : originalName },
                new SqlParameter("@MimeType", SqlDbType.NVarChar, 128) { Value = imageType.Value.MimeType },
                new SqlParameter("@Checksum", SqlDbType.NVarChar, 256) { Value = "sha256:" + Convert.ToHexString(SHA256.HashData(bytes)) });

            DraftChangeResponse response = ToChangeResponse(versionId, row, paperItemId);
            _logger.LogInformation("Setter {UserId} attached image {AttachmentId} to item {ItemId} in paper version {VersionId}", actor.UserId, response.AttachmentId, paperItemId, versionId);
            return response;
        }
        catch
        {
            // ? Do not leave an unlinked image behind
            _fileStorage.Delete(storageKey);
            throw;
        }
    }

    // * Set the order of a question's images (every image exactly once)
    public async Task<DraftChangeResponse> ReorderAttachmentsAsync(ActorContext actor, int versionId, int paperItemId, ReorderAttachmentsRequest request)
    {
        VersionContext context = await LoadSetterContextAsync(actor, versionId, request.ExpectedRowVersion);
        int questionVersionId = await RequireLiveItemAsync(versionId, paperItemId);

        // ORIGINAL LINQ (kept for reference)
        // List<int> current = await _db.QuestionAttachments.AsNoTracking()
        //     .Where(a => a.QuestionVersionId == questionVersionId)
        //     .Select(a => a.AttachmentId)
        //     .ToListAsync();
        List<int> current = await _db.Database
            .SqlQuery<int>($@"
                SELECT attachment_id AS Value
                FROM dbo.QUESTION_ATTACHMENT
                WHERE question_version_id = {questionVersionId}")
            .ToListAsync();
        if (request.AttachmentIds.Count != request.AttachmentIds.Distinct().Count() || !current.OrderBy(i => i).SequenceEqual(request.AttachmentIds.OrderBy(i => i)))
        {
            throw new ApiException(StatusCodes.Status400BadRequest, ErrorCodes.ValidationFailed, "List every image of this question exactly once.");
        }

        // ! Images of a question already in a frozen version are history; save a new question revision first
        // ORIGINAL LINQ (kept for reference)
        // bool usedByFrozen = await _db.PaperItems.AsNoTracking().AnyAsync(i => i.QuestionVersionId == questionVersionId && i.PaperVersion.FrozenAt != null);
        List<bool> frozenRows = await _db.Database
            .SqlQuery<bool>($@"
                SELECT CAST(CASE WHEN EXISTS (
                    SELECT 1
                    FROM dbo.PAPER_ITEM AS i
                    INNER JOIN dbo.PAPER_VERSION AS v ON v.paper_version_id = i.paper_version_id
                    WHERE i.question_version_id = {questionVersionId} AND v.frozen_at IS NOT NULL
                ) THEN 1 ELSE 0 END AS bit) AS Value")
            .ToListAsync();
        bool usedByFrozen = frozenRows[0];
        if (usedByFrozen)
        {
            throw new ApiException(StatusCodes.Status409Conflict, ErrorCodes.Conflict, "This question belongs to a frozen version. Save a new revision of it before reordering its images.");
        }

        // ? No procedure reorders images, so this runs the setter check and the update in one transaction
        byte[] expected = ParseRowVersion(request.ExpectedRowVersion);
        await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        try
        {
            await _db.Database.ExecuteSqlInterpolatedAsync($"EXEC dbo.usp_RequireDraftSetter @ActorId={actor.UserId}, @VersionId={versionId}, @ExpectedRowVersion={expected}");
            int position = 1;
            foreach (int attachmentId in request.AttachmentIds)
            {
                await _db.Database.ExecuteSqlInterpolatedAsync($"UPDATE dbo.QUESTION_ATTACHMENT SET display_order={position} WHERE attachment_id={attachmentId} AND question_version_id={questionVersionId}");
                position++;
            }

            await _db.Database.ExecuteSqlInterpolatedAsync($"UPDATE dbo.PAPER_VERSION SET content_hash=N'DRAFT' WHERE paper_version_id={versionId}");
            await transaction.CommitAsync();
        }
        catch (SqlException exception) when (StaleDraftErrors.Contains(exception.Number))
        {
            await transaction.RollbackAsync();
            await ThrowIfStaleAsync(versionId, request.ExpectedRowVersion);
            throw;
        }

        // ORIGINAL LINQ (kept for reference)
        // byte[] rowVersion = await _db.PaperVersions.AsNoTracking().Where(v => v.PaperVersionId == versionId).Select(v => v.RowVersion).FirstAsync();
        List<VersionTokenRow> tokenRows = await _db.Database
            .SqlQuery<VersionTokenRow>($@"
                SELECT TOP (1) row_version AS RowVersion, frozen_at AS FrozenAt
                FROM dbo.PAPER_VERSION
                WHERE paper_version_id = {versionId}")
            .ToListAsync();
        byte[] rowVersion = tokenRows.First().RowVersion;
        return new DraftChangeResponse { PaperVersionId = versionId, RowVersion = Convert.ToBase64String(rowVersion), PaperItemId = paperItemId };
    }

    public async Task<DraftChangeResponse> RemoveAttachmentAsync(ActorContext actor, int versionId, int attachmentId, string expectedRowVersion)
    {
        VersionContext context = await LoadSetterContextAsync(actor, versionId, expectedRowVersion);
        // ORIGINAL LINQ (kept for reference)
        // bool inDraft = await _db.QuestionAttachments.AsNoTracking()
        //     .AnyAsync(a => a.AttachmentId == attachmentId && _db.PaperItems.Any(i => i.PaperVersionId == versionId && i.QuestionVersionId == a.QuestionVersionId));
        List<bool> inDraftRows = await _db.Database
            .SqlQuery<bool>($@"
                SELECT CAST(CASE WHEN EXISTS (
                    SELECT 1 FROM dbo.QUESTION_ATTACHMENT AS a
                    WHERE a.attachment_id = {attachmentId}
                        AND EXISTS (
                            SELECT 1 FROM dbo.PAPER_ITEM AS i
                            WHERE i.paper_version_id = {versionId} AND i.question_version_id = a.question_version_id)
                ) THEN 1 ELSE 0 END AS bit) AS Value")
            .ToListAsync();
        bool inDraft = inDraftRows[0];
        if (!inDraft)
        {
            throw new ApiException(StatusCodes.Status404NotFound, ErrorCodes.NotFound, "Image not found in this draft.");
        }

        Dictionary<string, object?> row = await RunDraftProcedureAsync(context, expectedRowVersion, "dbo.usp_RemoveQuestionAttachment",
            new SqlParameter("@ActorId", SqlDbType.Int) { Value = actor.UserId },
            new SqlParameter("@VersionId", SqlDbType.Int) { Value = versionId },
            new SqlParameter("@ExpectedRowVersion", SqlDbType.Binary, 8) { Value = ParseRowVersion(expectedRowVersion) },
            new SqlParameter("@AttachmentId", SqlDbType.Int) { Value = attachmentId });
        return ToChangeResponse(versionId, row);
    }

    // * Find an image for authorized streaming
    public async Task<StoredFile> GetAttachmentFileAsync(ActorContext actor, int versionId, int attachmentId)
    {
        VersionContext context = await LoadContextAsync(actor, versionId);
        await RequireReadAccessAsync(actor, context);

        // ? The image must belong to a question of this version (as usp_GetQuestionAttachments returns them)
        // ORIGINAL LINQ (kept for reference)
        // var file = await _db.QuestionAttachments.AsNoTracking()
        //     .Where(a => a.AttachmentId == attachmentId && _db.PaperItems.Any(i => i.PaperVersionId == versionId && i.QuestionVersionId == a.QuestionVersionId))
        //     .Select(a => new { a.FileAsset.StorageKey, a.FileAsset.MimeType, a.FileAsset.OriginalName })
        //     .FirstOrDefaultAsync();
        List<AttachmentFileRow> fileRows = await _db.Database
            .SqlQuery<AttachmentFileRow>($@"
                SELECT TOP (1) f.storage_key AS StorageKey, f.mime_type AS MimeType, f.original_name AS OriginalName
                FROM dbo.QUESTION_ATTACHMENT AS a
                INNER JOIN dbo.FILE_ASSET AS f ON f.file_asset_id = a.file_asset_id
                WHERE a.attachment_id = {attachmentId}
                    AND EXISTS (
                        SELECT 1 FROM dbo.PAPER_ITEM AS i
                        WHERE i.paper_version_id = {versionId} AND i.question_version_id = a.question_version_id)")
            .ToListAsync();
        AttachmentFileRow? file = fileRows.Count > 0 ? fileRows[0] : null;
        if (file == null)
        {
            throw new ApiException(StatusCodes.Status404NotFound, ErrorCodes.NotFound, "Image not found in this paper version.");
        }

        string fullPath = _fileStorage.GetFullPath(file.StorageKey);
        if (!File.Exists(fullPath))
        {
            _logger.LogWarning("Question image file for attachment {AttachmentId} is missing from storage", attachmentId);
            throw new ApiException(StatusCodes.Status404NotFound, ErrorCodes.NotFound, "The image file is missing.");
        }

        return new StoredFile { FullPath = fullPath, MimeType = file.MimeType, FileName = file.OriginalName };
    }

    // ---------- Shared with archive and similarity ----------

    // * Check the actor may read this version; returns its course exam
    public async Task<VwCourseExam> RequireReaderAsync(ActorContext actor, int versionId)
    {
        VersionContext context = await LoadContextAsync(actor, versionId);
        await RequireReadAccessAsync(actor, context);
        return context.Exam;
    }

    // * Check the actor is the setter of this latest, unfrozen draft with the expected token
    public async Task<VwCourseExam> RequireEditingSetterAsync(ActorContext actor, int versionId, string expectedRowVersion)
    {
        VersionContext context = await LoadSetterContextAsync(actor, versionId, expectedRowVersion);
        return context.Exam;
    }

    // * Run a setter procedure on this draft; a stale token becomes 409 VERSION_CONFLICT
    public async Task<DraftChangeResponse> RunSetterProcedureAsync(int versionId, string expectedRowVersion, string procedureName, params SqlParameter[] parameters)
    {
        Dictionary<string, object?> row = await RunSetterProcedureRowAsync(versionId, expectedRowVersion, procedureName, parameters);
        return ToChangeResponse(versionId, row);
    }

    // * Same, returning the procedure's last result row as column name -> value
    public async Task<Dictionary<string, object?>> RunSetterProcedureRowAsync(int versionId, string expectedRowVersion, string procedureName, params SqlParameter[] parameters)
    {
        VersionContext context = new VersionContext { PaperVersionId = versionId };
        return await RunDraftProcedureAsync(context, expectedRowVersion, procedureName, parameters);
    }

    public static byte[] RowVersionBytes(string value)
    {
        return ParseRowVersion(value);
    }

    // ---------- Access and context ----------

    private async Task<VersionContext> LoadContextAsync(ActorContext actor, int versionId)
    {
        // ORIGINAL LINQ (kept for reference)
        // var version = await _db.PaperVersions.AsNoTracking()
        //     .Where(v => v.PaperVersionId == versionId && v.Paper.DeletedAt == null)
        //     .Select(v => new
        //     {
        //         v.PaperVersionId,
        //         v.PaperId,
        //         v.RevisionNumber,
        //         v.FrozenAt,
        //         v.RowVersion,
        //         v.Instructions,
        //         v.RequiredMarksSnapshot,
        //         v.DurationMinutesSnapshot,
        //         v.Paper.WorkflowStatus,
        //         v.Paper.CourseExamId
        //     })
        //     .FirstOrDefaultAsync();
        List<ContextVersionRow> versionRows = await _db.Database
            .SqlQuery<ContextVersionRow>($@"
                SELECT TOP (1)
                    v.paper_version_id AS PaperVersionId,
                    v.paper_id AS PaperId,
                    v.revision_number AS RevisionNumber,
                    v.frozen_at AS FrozenAt,
                    v.row_version AS [RowVersion],
                    v.instructions AS Instructions,
                    v.required_marks_snapshot AS RequiredMarksSnapshot,
                    v.duration_minutes_snapshot AS DurationMinutesSnapshot,
                    p.workflow_status AS WorkflowStatus,
                    p.course_exam_id AS CourseExamId
                FROM dbo.PAPER_VERSION AS v
                INNER JOIN dbo.PAPER AS p ON p.paper_id = v.paper_id
                WHERE v.paper_version_id = {versionId} AND p.deleted_at IS NULL")
            .ToListAsync();
        ContextVersionRow? version = versionRows.Count > 0 ? versionRows[0] : null;
        if (version == null)
        {
            throw new ApiException(StatusCodes.Status404NotFound, ErrorCodes.NotFound, "Paper version not found.");
        }

        VersionContext context = new VersionContext();
        context.PaperVersionId = version.PaperVersionId;
        context.PaperId = version.PaperId;
        context.RevisionNumber = version.RevisionNumber;
        context.FrozenAt = version.FrozenAt;
        context.RowVersion = version.RowVersion;
        context.Instructions = version.Instructions;
        context.RequiredMarks = version.RequiredMarksSnapshot;
        context.DurationMinutes = version.DurationMinutesSnapshot;
        context.PaperStatus = version.WorkflowStatus;
        // ORIGINAL LINQ (kept for reference)
        // context.Exam = await _db.VwCourseExams.AsNoTracking().FirstAsync(e => e.CourseExamId == version.CourseExamId);
        List<VwCourseExam> examRows = await _db.VwCourseExams
            .FromSqlInterpolated($@"
                SELECT TOP (1)
                    course_exam_id, offering_id, course_id, course_code, course_title,
                    session_id, session_name, exam_cycle_id, exam_type, lead_department_id,
                    outline_id, required_marks, duration_minutes, scope_locked_at
                FROM dbo.vw_CourseExam
                WHERE course_exam_id = {version.CourseExamId}")
            .AsNoTracking()
            .ToListAsync();
        context.Exam = examRows[0];
        // ORIGINAL LINQ (kept for reference)
        // context.LatestRevision = await _db.PaperVersions.AsNoTracking().Where(v => v.PaperId == version.PaperId).MaxAsync(v => v.RevisionNumber);
        List<int> latestRevisions = await _db.Database
            .SqlQuery<int>($@"SELECT MAX(revision_number) AS Value FROM dbo.PAPER_VERSION WHERE paper_id = {version.PaperId}")
            .ToListAsync();
        context.LatestRevision = latestRevisions[0];

        // ? Setter and contributor status only apply while acting as a teacher
        if (actor.IsRole(RoleCodes.Teacher))
        {
            // ORIGINAL LINQ (kept for reference)
            // context.IsSetter = await _db.PaperAssignments.AsNoTracking().AnyAsync(a => a.PaperId == version.PaperId && a.EndedAt == null && a.SetterUserId == actor.UserId);
            // context.IsContributor = context.IsSetter || await _db.PaperParticipants.AsNoTracking().AnyAsync(p => p.PaperId == version.PaperId && p.TeacherUserId == actor.UserId && p.LeftAt == null);
            List<bool> setterRows = await _db.Database
                .SqlQuery<bool>($@"
                    SELECT CAST(CASE WHEN EXISTS (
                        SELECT 1 FROM dbo.PAPER_ASSIGNMENT
                        WHERE paper_id = {version.PaperId} AND ended_at IS NULL AND setter_user_id = {actor.UserId}
                    ) THEN 1 ELSE 0 END AS bit) AS Value")
                .ToListAsync();
            context.IsSetter = setterRows[0];

            // * The setter is a contributor; anyone else must be a current participant of the paper
            context.IsContributor = context.IsSetter;
            if (!context.IsContributor)
            {
                List<bool> participantRows = await _db.Database
                    .SqlQuery<bool>($@"
                        SELECT CAST(CASE WHEN EXISTS (
                            SELECT 1 FROM dbo.PAPER_PARTICIPANT
                            WHERE paper_id = {version.PaperId} AND teacher_user_id = {actor.UserId} AND left_at IS NULL
                        ) THEN 1 ELSE 0 END AS bit) AS Value")
                    .ToListAsync();
                context.IsContributor = participantRows[0];
            }
        }

        return context;
    }

    private async Task RequireReadAccessAsync(ActorContext actor, VersionContext context)
    {
        if (actor.IsRole(RoleCodes.Director))
        {
            return;
        }

        if (actor.IsRole(RoleCodes.Hod) && (actor.DepartmentId == null || actor.DepartmentId == context.Exam.LeadDepartmentId))
        {
            return;
        }

        if (actor.IsRole(RoleCodes.Teacher) && context.IsContributor)
        {
            return;
        }

        // ? An active Acting Director may review drafts like the Director
        DateTime now = DateTime.UtcNow;
        // ORIGINAL LINQ (kept for reference)
        // bool actingDirector = await _db.DirectorDelegations.AsNoTracking()
        //     .AnyAsync(d => d.DelegateUserId == actor.UserId && d.RevokedAt == null && d.StartsAt <= now && d.EndsAt > now);
        List<bool> delegationRows = await _db.Database
            .SqlQuery<bool>($@"
                SELECT CAST(CASE WHEN EXISTS (
                    SELECT 1 FROM dbo.DIRECTOR_DELEGATION
                    WHERE delegate_user_id = {actor.UserId} AND revoked_at IS NULL AND starts_at <= {now} AND ends_at > {now}
                ) THEN 1 ELSE 0 END AS bit) AS Value")
            .ToListAsync();
        bool actingDirector = delegationRows[0];
        if (actingDirector)
        {
            return;
        }

        throw new ApiException(StatusCodes.Status403Forbidden, ErrorCodes.Forbidden, "You do not have access to this paper.");
    }

    private static void RequireTeacherRole(ActorContext actor)
    {
        if (!actor.IsRole(RoleCodes.Teacher))
        {
            throw new ApiException(StatusCodes.Status403Forbidden, ErrorCodes.Forbidden, "Switch to your TEACHER role to edit the paper.");
        }
    }

    // * Context for changes only the setter may make
    private async Task<VersionContext> LoadSetterContextAsync(ActorContext actor, int versionId, string expectedRowVersion)
    {
        VersionContext context = await LoadContextAsync(actor, versionId);
        RequireTeacherRole(actor);
        if (!context.IsSetter)
        {
            throw new ApiException(StatusCodes.Status403Forbidden, ErrorCodes.Forbidden, "Only the paper setter can make this change.");
        }

        RequireEditable(context, expectedRowVersion);
        return context;
    }

    // ! Only the latest, unfrozen draft with the expected token may change
    private static void RequireEditable(VersionContext context, string expectedRowVersion)
    {
        if (context.FrozenAt != null)
        {
            throw new ApiException(StatusCodes.Status409Conflict, ErrorCodes.Conflict, "This version is frozen. Start a new revision to make changes.");
        }

        if (context.RevisionNumber != context.LatestRevision)
        {
            throw new ApiException(StatusCodes.Status409Conflict, ErrorCodes.Conflict, "Only the latest revision can be edited.");
        }

        byte[] expected = ParseRowVersion(expectedRowVersion);
        if (!expected.SequenceEqual(context.RowVersion))
        {
            throw VersionConflict(context.RowVersion);
        }
    }

    private async Task<int> RequireLiveItemAsync(int versionId, int paperItemId)
    {
        // ORIGINAL LINQ (kept for reference)
        // var item = await _db.PaperItems.AsNoTracking()
        //     .Where(i => i.PaperItemId == paperItemId && i.PaperVersionId == versionId)
        //     .Select(i => new { i.Placement, i.QuestionVersionId })
        //     .FirstOrDefaultAsync();
        List<LiveItemRow> itemRows = await _db.Database
            .SqlQuery<LiveItemRow>($@"
                SELECT TOP (1) placement AS Placement, question_version_id AS QuestionVersionId
                FROM dbo.PAPER_ITEM
                WHERE paper_item_id = {paperItemId} AND paper_version_id = {versionId}")
            .ToListAsync();
        LiveItemRow? item = itemRows.Count > 0 ? itemRows[0] : null;
        if (item == null || item.Placement == Placements.Trash)
        {
            throw new ApiException(StatusCodes.Status404NotFound, ErrorCodes.NotFound, "Question not found in this draft.");
        }

        return item.QuestionVersionId;
    }

    // * Run a draft procedure and return its first result row; a stale token becomes 409
    private async Task<Dictionary<string, object?>> RunDraftProcedureAsync(VersionContext context, string expectedRowVersion, string procedureName, params SqlParameter[] parameters)
    {
        Dictionary<string, object?> row = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        DbConnection connection = _db.Database.GetDbConnection();
        bool rejected = false;
        SqlException? failure = null;

        await _db.Database.OpenConnectionAsync();
        try
        {
            using DbCommand command = connection.CreateCommand();
            command.CommandText = procedureName;
            command.CommandType = CommandType.StoredProcedure;
            command.Parameters.AddRange(parameters);

            using DbDataReader reader = await command.ExecuteReaderAsync();

            // ? The useful row is in the last result set that has rows
            do
            {
                while (await reader.ReadAsync())
                {
                    row.Clear();
                    for (int index = 0; index < reader.FieldCount; index++)
                    {
                        row[reader.GetName(index)] = reader.IsDBNull(index) ? null : reader.GetValue(index);
                    }
                }
            }
            while (await reader.NextResultAsync());
        }
        catch (SqlException exception) when (StaleDraftErrors.Contains(exception.Number))
        {
            rejected = true;
            failure = exception;
        }
        finally
        {
            await _db.Database.CloseConnectionAsync();
        }

        if (rejected)
        {
            // ? Someone else may have changed the draft between our check and the procedure
            await ThrowIfStaleAsync(context.PaperVersionId, expectedRowVersion);
            throw failure!;
        }

        return row;
    }

    private async Task ThrowIfStaleAsync(int versionId, string expectedRowVersion)
    {
        // ORIGINAL LINQ (kept for reference)
        // var current = await _db.PaperVersions.AsNoTracking()
        //     .Where(v => v.PaperVersionId == versionId)
        //     .Select(v => new { v.RowVersion, v.FrozenAt })
        //     .FirstOrDefaultAsync();
        List<VersionTokenRow> currentRows = await _db.Database
            .SqlQuery<VersionTokenRow>($@"
                SELECT TOP (1) row_version AS RowVersion, frozen_at AS FrozenAt
                FROM dbo.PAPER_VERSION
                WHERE paper_version_id = {versionId}")
            .ToListAsync();
        VersionTokenRow? current = currentRows.Count > 0 ? currentRows[0] : null;
        if (current != null && current.FrozenAt != null)
        {
            throw new ApiException(StatusCodes.Status409Conflict, ErrorCodes.Conflict, "This version is frozen. Start a new revision to make changes.");
        }

        if (current != null && !current.RowVersion.SequenceEqual(ParseRowVersion(expectedRowVersion)))
        {
            throw VersionConflict(current.RowVersion);
        }
    }

    private static ApiException VersionConflict(byte[] currentRowVersion)
    {
        Dictionary<string, string[]> details = new Dictionary<string, string[]> { ["currentRowVersion"] = new[] { Convert.ToBase64String(currentRowVersion) } };
        return new ApiException(StatusCodes.Status409Conflict, ErrorCodes.VersionConflict,
            "Someone else changed this draft. Reload the workspace and apply your change again.", details);
    }

    private static byte[] ParseRowVersion(string value)
    {
        Span<byte> buffer = stackalloc byte[16];
        if (string.IsNullOrWhiteSpace(value) || !Convert.TryFromBase64String(value.Trim(), buffer, out int written) || written != 8)
        {
            throw new ApiException(StatusCodes.Status400BadRequest, ErrorCodes.ValidationFailed, "expectedRowVersion must be the rowVersion value from the workspace.");
        }

        return buffer.Slice(0, 8).ToArray();
    }

    private static DraftChangeResponse ToChangeResponse(int versionId, Dictionary<string, object?> row, int? paperItemId = null)
    {
        DraftChangeResponse response = new DraftChangeResponse();
        response.PaperVersionId = row.TryGetValue("paper_version_id", out object? versionValue) && versionValue != null ? Convert.ToInt32(versionValue) : versionId;
        response.RowVersion = row.TryGetValue("row_version", out object? token) && token is byte[] bytes ? Convert.ToBase64String(bytes) : "";
        response.PaperItemId = row.TryGetValue("paper_item_id", out object? item) && item != null ? Convert.ToInt32(item) : paperItemId;
        response.QuestionVersionId = row.TryGetValue("question_version_id", out object? question) && question != null ? Convert.ToInt32(question) : null;
        response.AttachmentId = row.TryGetValue("attachment_id", out object? attachment) && attachment != null ? Convert.ToInt32(attachment) : null;
        return response;
    }

    // ---------- Workspace items ----------

    private async Task<List<WorkspaceItemResponse>> BuildItemsAsync(ActorContext actor, VersionContext context, bool includeTrash)
    {
        // ORIGINAL LINQ (kept for reference)
        // var items = await _db.PaperItems.AsNoTracking()
        //     .Where(i => i.PaperVersionId == context.PaperVersionId && (includeTrash || i.Placement != Placements.Trash))
        //     .Select(i => new
        //     {
        //         i.PaperItemId,
        //         i.Placement,
        //         i.SortOrder,
        //         i.DisplayNumber,
        //         i.QuestionVersionId,
        //         i.QuestionVersion.QuestionId,
        //         i.QuestionVersion.RevisionNumber,
        //         i.QuestionVersion.PromptText,
        //         i.QuestionVersion.Difficulty,
        //         i.QuestionVersion.Question.AuthorUserId,
        //         AuthorName = i.QuestionVersion.Question.AuthorUser.FullName
        //     })
        //     .ToListAsync();
        int includeTrashFlag = includeTrash ? 1 : 0;
        List<ItemRow> items = await _db.Database
            .SqlQuery<ItemRow>($@"
                SELECT
                    i.paper_item_id AS PaperItemId,
                    i.placement AS Placement,
                    i.sort_order AS SortOrder,
                    i.display_number AS DisplayNumber,
                    i.question_version_id AS QuestionVersionId,
                    v.question_id AS QuestionId,
                    v.revision_number AS RevisionNumber,
                    v.prompt_text AS PromptText,
                    v.difficulty AS Difficulty,
                    q.author_user_id AS AuthorUserId,
                    u.full_name AS AuthorName
                FROM dbo.PAPER_ITEM AS i
                INNER JOIN dbo.QUESTION_VERSION AS v ON v.question_version_id = i.question_version_id
                INNER JOIN dbo.QUESTION AS q ON q.question_id = v.question_id
                INNER JOIN dbo.APP_USER AS u ON u.user_id = q.author_user_id
                WHERE i.paper_version_id = {context.PaperVersionId}
                    AND ({includeTrashFlag} = 1 OR i.placement <> N'TRASH')")
            .ToListAsync();
        List<int> questionVersionIds = items.Select(i => i.QuestionVersionId).ToList();
        HashSet<int> assignedToMe = context.IsContributor ? await GetAssignedQuestionIdsAsync(actor, context.PaperId) : new HashSet<int>();

        // ORIGINAL LINQ (kept for reference)
        // var parts = await _db.QuestionParts.AsNoTracking()
        //     .Where(p => questionVersionIds.Contains(p.QuestionVersionId))
        //     .OrderBy(p => p.PartOrder)
        //     .Select(p => new { p.QuestionPartId, p.QuestionVersionId, p.ParentPartId, p.PartKind, p.PartLabel, p.PartOrder, p.PartText, p.TopicId, TopicTitle = p.Topic == null ? null : p.Topic.TopicTitle, p.Marks, p.Difficulty })
        //     .ToListAsync();
        string questionVersionIdsJson = JsonSerializer.Serialize(questionVersionIds);
        List<PartRow> parts = await _db.Database
            .SqlQuery<PartRow>($@"
                SELECT
                    p.question_part_id AS QuestionPartId,
                    p.question_version_id AS QuestionVersionId,
                    p.parent_part_id AS ParentPartId,
                    p.part_kind AS PartKind,
                    p.part_label AS PartLabel,
                    p.part_order AS PartOrder,
                    p.part_text AS PartText,
                    p.topic_id AS TopicId,
                    t.topic_title AS TopicTitle,
                    p.marks AS Marks,
                    p.difficulty AS Difficulty
                FROM dbo.QUESTION_PART AS p
                LEFT JOIN dbo.TOPIC AS t ON t.topic_id = p.topic_id
                WHERE p.question_version_id IN (SELECT CAST(value AS int) FROM OPENJSON({questionVersionIdsJson}))
                ORDER BY p.part_order")
            .ToListAsync();
        Dictionary<int, int> partKeys = parts.ToDictionary(p => p.QuestionPartId, p => p.PartOrder);

        // ORIGINAL LINQ (kept for reference)
        // var mappings = await _db.CloMappings.AsNoTracking()
        //     .Where(m => questionVersionIds.Contains(m.QuestionVersionId))
        //     .Select(m => new { m.MappingId, m.QuestionVersionId, m.QuestionPartId, m.ExamCloId, m.ExamClo.Clo.CloCode })
        //     .ToListAsync();
        List<MappingRow> mappings = await _db.Database
            .SqlQuery<MappingRow>($@"
                SELECT
                    m.mapping_id AS MappingId,
                    m.question_version_id AS QuestionVersionId,
                    m.question_part_id AS QuestionPartId,
                    m.exam_clo_id AS ExamCloId,
                    c.clo_code AS CloCode
                FROM dbo.CLO_MAPPING AS m
                INNER JOIN dbo.EXAM_CLO AS e ON e.exam_clo_id = m.exam_clo_id
                INNER JOIN dbo.CLO AS c ON c.clo_id = e.clo_id
                WHERE m.question_version_id IN (SELECT CAST(value AS int) FROM OPENJSON({questionVersionIdsJson}))")
            .ToListAsync();
        // ORIGINAL LINQ (kept for reference)
        // var attachments = await _db.QuestionAttachments.AsNoTracking()
        //     .Where(a => questionVersionIds.Contains(a.QuestionVersionId))
        //     .OrderBy(a => a.DisplayOrder).ThenBy(a => a.AttachmentId)
        //     .Select(a => new { a.AttachmentId, a.QuestionVersionId, a.QuestionPartId, a.DisplayOrder, a.FileAsset.OriginalName, a.FileAsset.MimeType })
        //     .ToListAsync();
        List<AttachmentRow> attachments = await _db.Database
            .SqlQuery<AttachmentRow>($@"
                SELECT
                    a.attachment_id AS AttachmentId,
                    a.question_version_id AS QuestionVersionId,
                    a.question_part_id AS QuestionPartId,
                    a.display_order AS DisplayOrder,
                    f.original_name AS OriginalName,
                    f.mime_type AS MimeType
                FROM dbo.QUESTION_ATTACHMENT AS a
                INNER JOIN dbo.FILE_ASSET AS f ON f.file_asset_id = a.file_asset_id
                WHERE a.question_version_id IN (SELECT CAST(value AS int) FROM OPENJSON({questionVersionIdsJson}))
                ORDER BY a.display_order, a.attachment_id")
            .ToListAsync();

        List<WorkspaceItemResponse> result = new List<WorkspaceItemResponse>();
        foreach (ItemRow item in items)
        {
            WorkspaceItemResponse response = new WorkspaceItemResponse();
            response.PaperItemId = item.PaperItemId;
            response.Placement = item.Placement;
            response.SortOrder = item.SortOrder;
            response.DisplayNumber = item.DisplayNumber;
            response.QuestionId = item.QuestionId;
            response.QuestionVersionId = item.QuestionVersionId;
            response.QuestionRevision = item.RevisionNumber;
            response.Prompt = item.PromptText;
            response.Difficulty = item.Difficulty;
            response.AuthorUserId = item.AuthorUserId;
            response.AuthorName = item.AuthorName;
            bool ownExtra = item.AuthorUserId == actor.UserId && item.Placement == Placements.Extra;
            response.CanEdit = context.IsEditable && (context.IsSetter || (context.IsContributor && (ownExtra || assignedToMe.Contains(item.QuestionId))));

            foreach (PartRow part in parts.Where(p => p.QuestionVersionId == item.QuestionVersionId))
            {
                response.Parts.Add(new WorkspacePartResponse
                {
                    QuestionPartId = part.QuestionPartId,
                    Key = part.PartOrder,
                    ParentKey = part.ParentPartId == null ? null : partKeys[part.ParentPartId.Value],
                    Kind = part.PartKind,
                    Label = part.PartLabel,
                    Text = part.PartText,
                    TopicId = part.TopicId,
                    TopicTitle = part.TopicTitle,
                    Marks = part.Marks,
                    Difficulty = part.Difficulty
                });
            }

            response.Marks = response.Parts.Where(p => p.Kind == "ITEM").Sum(p => p.Marks ?? 0);
            response.CloMappings = mappings
                .Where(m => m.QuestionVersionId == item.QuestionVersionId)
                .Select(m => new WorkspaceMappingResponse { MappingId = m.MappingId, PartKey = m.QuestionPartId == null ? null : partKeys[m.QuestionPartId.Value], ExamCloId = m.ExamCloId, CloCode = m.CloCode })
                .ToList();
            response.Attachments = attachments
                .Where(a => a.QuestionVersionId == item.QuestionVersionId)
                .Select(a => new WorkspaceAttachmentResponse
                {
                    AttachmentId = a.AttachmentId,
                    DisplayOrder = a.DisplayOrder,
                    PartKey = a.QuestionPartId == null ? null : partKeys[a.QuestionPartId.Value],
                    FileName = a.OriginalName,
                    MimeType = a.MimeType,
                    Url = $"/api/paper-versions/{context.PaperVersionId}/attachments/{a.AttachmentId}/file"
                })
                .ToList();
            result.Add(response);
        }

        return result;
    }
}

// * A stored file ready to stream
public class StoredFile
{
    public string FullPath { get; set; } = "";
    public string MimeType { get; set; } = "";
    public string FileName { get; set; } = "";
}
