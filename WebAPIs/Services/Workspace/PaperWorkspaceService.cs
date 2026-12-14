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
        response.CommonTopics = await _db.ExamCommonTopics.AsNoTracking()
            .Where(t => t.CourseExamId == context.Exam.CourseExamId)
            .OrderBy(t => t.Topic.SortOrder)
            .Select(t => new OutlineTopicResponse { TopicId = t.TopicId, TopicTitle = t.Topic.TopicTitle, ParentTopicId = t.Topic.ParentTopicId, WeekNumber = t.Topic.WeekNumber, SortOrder = t.Topic.SortOrder })
            .ToListAsync();
        response.ExamClos = await _db.ExamClos.AsNoTracking()
            .Where(e => e.CourseExamId == context.Exam.CourseExamId)
            .OrderBy(e => e.Clo.CloCode)
            .Select(e => new ExamCloOption { ExamCloId = e.ExamCloId, CloCode = e.Clo.CloCode, CloStatement = e.Clo.CloStatement })
            .ToListAsync();

        List<WorkspaceItemResponse> items = await BuildItemsAsync(actor, context, includeTrash: false);
        response.MainItems = items.Where(i => i.Placement == Placements.Main).OrderBy(i => i.SortOrder).ToList();
        response.ExtraItems = items.Where(i => i.Placement == Placements.Extra).OrderBy(i => i.SortOrder).ToList();
        response.MainQuestionCount = response.MainItems.Count;
        response.MainMarks = response.MainItems.Sum(i => i.Marks);
        response.MarksMatch = response.MainMarks == response.RequiredMarks;
        response.TrashCount = await _db.PaperItems.AsNoTracking().CountAsync(i => i.PaperVersionId == versionId && i.Placement == Placements.Trash);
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

        return await _db.DraftItemTrashes.AsNoTracking()
            .Where(t => t.PaperItem.PaperVersionId == versionId)
            .OrderByDescending(t => t.RemovedAt)
            .Select(t => new TrashItemResponse
            {
                PaperItemId = t.PaperItemId,
                Prompt = t.PaperItem.QuestionVersion.PromptText,
                OriginalPlacement = t.OriginalPlacement,
                RemovedAtUtc = DateTime.SpecifyKind(t.RemovedAt, DateTimeKind.Utc),
                RemovedBy = t.RemovedByUser.FullName
            })
            .ToListAsync();
    }

    public async Task<List<PaperVersionListItem>> GetVersionsAsync(ActorContext actor, int paperId)
    {
        int? latestVersionId = await _db.PaperVersions.AsNoTracking()
            .Where(v => v.PaperId == paperId)
            .OrderByDescending(v => v.RevisionNumber)
            .Select(v => (int?)v.PaperVersionId)
            .FirstOrDefaultAsync();
        if (latestVersionId == null)
        {
            throw new ApiException(StatusCodes.Status404NotFound, ErrorCodes.NotFound, "This paper has no draft yet.");
        }

        VersionContext context = await LoadContextAsync(actor, latestVersionId.Value);
        await RequireReadAccessAsync(actor, context);

        var versions = await _db.PaperVersions.AsNoTracking()
            .Where(v => v.PaperId == paperId)
            .OrderByDescending(v => v.RevisionNumber)
            .Select(v => new { v.PaperVersionId, v.RevisionNumber, v.FrozenAt, v.RevisionReason, v.CreatedAt, v.CreatedByUser.FullName, v.BasedOnVersionId })
            .ToListAsync();
        List<int> ids = versions.Select(v => v.PaperVersionId).ToList();
        var summaries = await _db.VwPaperVersionSummaries.AsNoTracking()
            .Where(s => ids.Contains(s.PaperVersionId))
            .Select(s => new { s.PaperVersionId, s.MainQuestionCount, s.AddedMarks })
            .ToListAsync();

        List<PaperVersionListItem> list = new List<PaperVersionListItem>();
        foreach (var version in versions)
        {
            var summary = summaries.FirstOrDefault(s => s.PaperVersionId == version.PaperVersionId);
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
        var question = await _db.QuestionVersions.AsNoTracking()
            .Where(v => v.QuestionVersionId == questionVersionId)
            .Select(v => new { v.QuestionId, v.Question.PaperId })
            .FirstOrDefaultAsync();
        if (question == null)
        {
            throw new ApiException(StatusCodes.Status404NotFound, ErrorCodes.NotFound, "Question not found.");
        }

        int latestVersionId = await _db.PaperVersions.AsNoTracking()
            .Where(v => v.PaperId == question.PaperId)
            .OrderByDescending(v => v.RevisionNumber)
            .Select(v => v.PaperVersionId)
            .FirstAsync();
        VersionContext context = await LoadContextAsync(actor, latestVersionId);
        await RequireReadAccessAsync(actor, context);

        return await _db.QuestionVersions.AsNoTracking()
            .Where(v => v.QuestionId == question.QuestionId)
            .OrderByDescending(v => v.RevisionNumber)
            .Select(v => new QuestionRevisionResponse
            {
                QuestionVersionId = v.QuestionVersionId,
                RevisionNumber = v.RevisionNumber,
                Prompt = v.PromptText,
                Difficulty = v.Difficulty,
                CreatedAtUtc = DateTime.SpecifyKind(v.CreatedAt, DateTimeKind.Utc),
                CreatedBy = v.CreatedByUser.FullName
            })
            .ToListAsync();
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
            bool mine = await _db.QuestionAssignments.AsNoTracking().AnyAsync(a => a.QuestionAssignmentId == request.QuestionAssignmentId
                && a.PaperId == context.PaperId && a.AssignedToUserId == actor.UserId && a.QuestionId == null && a.CancelledAt == null);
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
            var item = await _db.PaperItems.AsNoTracking()
                .Where(i => i.PaperItemId == paperItemId && i.PaperVersionId == versionId)
                .Select(i => new { i.Placement, i.QuestionVersion.QuestionId, i.QuestionVersion.Question.AuthorUserId })
                .FirstOrDefaultAsync();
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
        return await _db.QuestionAssignments.AsNoTracking()
            .Where(a => a.PaperId == paperId && a.QuestionId == null && a.CancelledAt == null)
            .OrderBy(a => a.SortOrder)
            .Select(a => new QuestionAssignmentResponse
            {
                QuestionAssignmentId = a.QuestionAssignmentId,
                SortOrder = a.SortOrder,
                TeacherUserId = a.AssignedToUserId,
                TeacherName = a.AssignedToUser.FullName,
                IsMine = a.AssignedToUserId == actor.UserId
            })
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

        List<int> ids = await _db.QuestionAssignments.AsNoTracking()
            .Where(a => a.PaperId == paperId && a.AssignedToUserId == actor.UserId && a.QuestionId != null && a.CancelledAt == null)
            .Select(a => a.QuestionId!.Value)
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
        bool open = await _db.QuestionAssignments.AsNoTracking()
            .AnyAsync(a => a.QuestionAssignmentId == assignmentId && a.PaperId == paperId && a.QuestionId == null && a.CancelledAt == null);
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
        List<int> tabItems = await _db.PaperItems.AsNoTracking()
            .Where(i => i.PaperVersionId == versionId && i.Placement == request.Placement)
            .Select(i => i.PaperItemId)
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
        string? placement = await _db.PaperItems.AsNoTracking()
            .Where(i => i.PaperItemId == paperItemId && i.PaperVersionId == versionId)
            .Select(i => i.Placement)
            .FirstOrDefaultAsync();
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
            partId = await _db.QuestionParts.AsNoTracking()
                .Where(p => p.QuestionVersionId == questionVersionId && p.PartOrder == partKey)
                .Select(p => (int?)p.QuestionPartId)
                .FirstOrDefaultAsync();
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

        int order = displayOrder ?? (await _db.QuestionAttachments.AsNoTracking()
            .Where(a => a.QuestionVersionId == questionVersionId)
            .Select(a => (int?)a.DisplayOrder)
            .MaxAsync() ?? 0) + 1;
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

        List<int> current = await _db.QuestionAttachments.AsNoTracking()
            .Where(a => a.QuestionVersionId == questionVersionId)
            .Select(a => a.AttachmentId)
            .ToListAsync();
        if (request.AttachmentIds.Count != request.AttachmentIds.Distinct().Count() || !current.OrderBy(i => i).SequenceEqual(request.AttachmentIds.OrderBy(i => i)))
        {
            throw new ApiException(StatusCodes.Status400BadRequest, ErrorCodes.ValidationFailed, "List every image of this question exactly once.");
        }

        // ! Images of a question already in a frozen version are history; save a new question revision first
        bool usedByFrozen = await _db.PaperItems.AsNoTracking().AnyAsync(i => i.QuestionVersionId == questionVersionId && i.PaperVersion.FrozenAt != null);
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

        byte[] rowVersion = await _db.PaperVersions.AsNoTracking().Where(v => v.PaperVersionId == versionId).Select(v => v.RowVersion).FirstAsync();
        return new DraftChangeResponse { PaperVersionId = versionId, RowVersion = Convert.ToBase64String(rowVersion), PaperItemId = paperItemId };
    }

    public async Task<DraftChangeResponse> RemoveAttachmentAsync(ActorContext actor, int versionId, int attachmentId, string expectedRowVersion)
    {
        VersionContext context = await LoadSetterContextAsync(actor, versionId, expectedRowVersion);
        bool inDraft = await _db.QuestionAttachments.AsNoTracking()
            .AnyAsync(a => a.AttachmentId == attachmentId && _db.PaperItems.Any(i => i.PaperVersionId == versionId && i.QuestionVersionId == a.QuestionVersionId));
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
        var file = await _db.QuestionAttachments.AsNoTracking()
            .Where(a => a.AttachmentId == attachmentId && _db.PaperItems.Any(i => i.PaperVersionId == versionId && i.QuestionVersionId == a.QuestionVersionId))
            .Select(a => new { a.FileAsset.StorageKey, a.FileAsset.MimeType, a.FileAsset.OriginalName })
            .FirstOrDefaultAsync();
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
        var item = await _db.PaperItems.AsNoTracking()
            .Where(i => i.PaperItemId == paperItemId && i.PaperVersionId == versionId)
            .Select(i => new { i.Placement, i.QuestionVersionId })
            .FirstOrDefaultAsync();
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
        var current = await _db.PaperVersions.AsNoTracking()
            .Where(v => v.PaperVersionId == versionId)
            .Select(v => new { v.RowVersion, v.FrozenAt })
            .FirstOrDefaultAsync();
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
        var items = await _db.PaperItems.AsNoTracking()
            .Where(i => i.PaperVersionId == context.PaperVersionId && (includeTrash || i.Placement != Placements.Trash))
            .Select(i => new
            {
                i.PaperItemId,
                i.Placement,
                i.SortOrder,
                i.DisplayNumber,
                i.QuestionVersionId,
                i.QuestionVersion.QuestionId,
                i.QuestionVersion.RevisionNumber,
                i.QuestionVersion.PromptText,
                i.QuestionVersion.Difficulty,
                i.QuestionVersion.Question.AuthorUserId,
                AuthorName = i.QuestionVersion.Question.AuthorUser.FullName
            })
            .ToListAsync();
        List<int> questionVersionIds = items.Select(i => i.QuestionVersionId).ToList();
        HashSet<int> assignedToMe = context.IsContributor ? await GetAssignedQuestionIdsAsync(actor, context.PaperId) : new HashSet<int>();

        var parts = await _db.QuestionParts.AsNoTracking()
            .Where(p => questionVersionIds.Contains(p.QuestionVersionId))
            .OrderBy(p => p.PartOrder)
            .Select(p => new { p.QuestionPartId, p.QuestionVersionId, p.ParentPartId, p.PartKind, p.PartLabel, p.PartOrder, p.PartText, p.TopicId, TopicTitle = p.Topic == null ? null : p.Topic.TopicTitle, p.Marks, p.Difficulty })
            .ToListAsync();
        Dictionary<int, int> partKeys = parts.ToDictionary(p => p.QuestionPartId, p => p.PartOrder);

        var mappings = await _db.CloMappings.AsNoTracking()
            .Where(m => questionVersionIds.Contains(m.QuestionVersionId))
            .Select(m => new { m.MappingId, m.QuestionVersionId, m.QuestionPartId, m.ExamCloId, m.ExamClo.Clo.CloCode })
            .ToListAsync();
        var attachments = await _db.QuestionAttachments.AsNoTracking()
            .Where(a => questionVersionIds.Contains(a.QuestionVersionId))
            .OrderBy(a => a.DisplayOrder).ThenBy(a => a.AttachmentId)
            .Select(a => new { a.AttachmentId, a.QuestionVersionId, a.QuestionPartId, a.DisplayOrder, a.FileAsset.OriginalName, a.FileAsset.MimeType })
            .ToListAsync();

        List<WorkspaceItemResponse> result = new List<WorkspaceItemResponse>();
        foreach (var item in items)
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

            foreach (var part in parts.Where(p => p.QuestionVersionId == item.QuestionVersionId))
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
