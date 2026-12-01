using System.Data;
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
using WebAPIs.Services.Notifications;
using WebAPIs.Services.Workspace;

namespace WebAPIs.Services.Reviews;

// * Review of submitted papers: optional HOD review, Director feedback, Request Changes, Director edits and approval
// ? Rules come from the database:
// ?   - dbo.usp_ReviewPaper: HOD stage only from SUBMITTED; Director stage from SUBMITTED or HOD_REVIEWED;
// ?     Request Changes needs a reason; approval needs every CLO check ALIGNED and records the exact revision
// ?   - dbo.usp_MarkQuestionViewed / usp_AddComment / usp_ResolveQuestionFeedback: Viewed and Resolved are separate;
// ?     only the reviewer who wrote formal question feedback resolves it; replies are open to the paper's staff
// ?   - dbo.usp_SaveQuestion with a submission: a Director edit makes a new frozen revision with editor and reason
public class ReviewService
{
    private static readonly string[] ReviewableStates = { "SUBMITTED", "HOD_REVIEWED" };

    private readonly BiitDbContext _db;
    private readonly PaperWorkspaceService _workspace;
    private readonly QuestionValidator _questionValidator;
    private readonly DirectorAuthority _directorAuthority;
    private readonly NotificationService _notifications;
    private readonly ILogger<ReviewService> _logger;

    public ReviewService(BiitDbContext db, PaperWorkspaceService workspace, QuestionValidator questionValidator, DirectorAuthority directorAuthority, NotificationService notifications, ILogger<ReviewService> logger)
    {
        _notifications = notifications;
        _db = db;
        _workspace = workspace;
        _questionValidator = questionValidator;
        _directorAuthority = directorAuthority;
        _logger = logger;
    }

    // ---------- Queue and submission ----------

    // * Papers waiting for this reviewer: Director sees SUBMITTED and HOD_REVIEWED; an HOD sees SUBMITTED in their department
    public async Task<List<ReviewQueueItem>> GetQueueAsync(ActorContext actor)
    {
        bool isDirector = await _directorAuthority.HasAuthorityAsync(actor);
        bool isHod = actor.IsRole(RoleCodes.Hod);
        if (!isDirector && !isHod)
        {
            throw new ApiException(StatusCodes.Status403Forbidden, ErrorCodes.Forbidden, "Only reviewers have a review queue.");
        }

        var papers = await _db.Papers.AsNoTracking()
            .Where(p => p.DeletedAt == null && (isDirector ? ReviewableStates.Contains(p.WorkflowStatus) : p.WorkflowStatus == "SUBMITTED"))
            .Where(p => isDirector || actor.DepartmentId == null || p.CourseExam.Offering.LeadDepartmentId == actor.DepartmentId)
            .Select(p => new
            {
                p.PaperId,
                p.WorkflowStatus,
                p.CourseExam.Offering.Course.CourseCode,
                p.CourseExam.Offering.Course.CourseTitle,
                p.CourseExam.ExamCycle.ExamType,
                Submission = _db.PaperSubmissions.Where(s => s.PaperVersion.PaperId == p.PaperId).OrderByDescending(s => s.SubmissionId)
                    .Select(s => new { s.SubmissionId, s.SubmittedAt }).FirstOrDefault(),
                Setter = _db.PaperAssignments.Where(a => a.PaperId == p.PaperId && a.EndedAt == null).Select(a => a.SetterUser.FullName).FirstOrDefault()
            })
            .ToListAsync();

        List<ReviewQueueItem> queue = new List<ReviewQueueItem>();
        foreach (var paper in papers.Where(p => p.Submission != null))
        {
            int latestVersion = await LatestReviewVersionIdAsync(paper.Submission!.SubmissionId);
            int revision = await _db.PaperVersions.AsNoTracking().Where(v => v.PaperVersionId == latestVersion).Select(v => v.RevisionNumber).FirstAsync();
            queue.Add(new ReviewQueueItem
            {
                PaperId = paper.PaperId,
                SubmissionId = paper.Submission.SubmissionId,
                PaperVersionId = latestVersion,
                RevisionNumber = revision,
                CourseCode = paper.CourseCode,
                CourseTitle = paper.CourseTitle,
                ExamType = paper.ExamType,
                PaperStatus = paper.WorkflowStatus,
                SetterName = paper.Setter ?? "",
                SubmittedAtUtc = DateTime.SpecifyKind(paper.Submission.SubmittedAt, DateTimeKind.Utc)
            });
        }

        return queue.OrderBy(q => q.SubmittedAtUtc).ToList();
    }

    public async Task<SubmissionDetailResponse> GetSubmissionAsync(ActorContext actor, int submissionId)
    {
        var submission = await FindSubmissionAsync(submissionId);
        await _workspace.RequireReaderAsync(actor, submission.PaperVersionId);

        SubmissionDetailResponse detail = new SubmissionDetailResponse();
        detail.SubmissionId = submission.SubmissionId;
        detail.SubmissionNumber = submission.SubmissionNumber;
        detail.PaperId = submission.PaperId;
        detail.PaperStatus = submission.WorkflowStatus;
        detail.CourseCode = submission.CourseCode;
        detail.ExamType = submission.ExamType;
        detail.SubmittedAtUtc = DateTime.SpecifyKind(submission.SubmittedAt, DateTimeKind.Utc);
        detail.SubmittedBy = submission.SubmittedBy;
        detail.Versions = await _db.PaperReviewVersions.AsNoTracking()
            .Where(r => r.SubmissionId == submissionId)
            .OrderBy(r => r.PaperVersion.RevisionNumber)
            .Select(r => new ReviewVersionResponse
            {
                PaperVersionId = r.PaperVersionId,
                RevisionNumber = r.PaperVersion.RevisionNumber,
                CreatedBy = r.PaperVersion.CreatedByUser.FullName,
                RevisionReason = r.PaperVersion.RevisionReason,
                CreatedAtUtc = DateTime.SpecifyKind(r.PaperVersion.CreatedAt, DateTimeKind.Utc)
            })
            .ToListAsync();
        detail.LatestReviewVersionId = detail.Versions.Last().PaperVersionId;
        detail.Reviews = await _db.Reviews.AsNoTracking()
            .Where(r => r.SubmissionId == submissionId)
            .OrderBy(r => r.ReviewId)
            .Select(r => new ReviewRecordResponse
            {
                ReviewId = r.ReviewId,
                Stage = r.ReviewStage,
                Decision = r.Decision,
                Feedback = r.Feedback,
                ReviewedVersionId = r.ReviewedVersionId,
                ReviewedRevisionNumber = r.ReviewedVersion.RevisionNumber,
                ReviewerName = r.ReviewerUser.FullName,
                DelegationId = r.DelegationId,
                ReviewedAtUtc = DateTime.SpecifyKind(r.ReviewedAt, DateTimeKind.Utc)
            })
            .ToListAsync();
        return detail;
    }

    // ---------- Decisions ----------

    public async Task<ReviewRecordResponse> DecideAsync(ActorContext actor, int submissionId, ReviewDecisionRequest request)
    {
        var submission = await FindSubmissionAsync(submissionId);

        // * Who decides at this stage
        int? delegationId = null;
        if (request.Stage == "HOD")
        {
            RequireHodOf(actor, submission.LeadDepartmentId);
        }
        else
        {
            delegationId = await _directorAuthority.RequireAsync(actor);
        }

        // * Sequence: HOD review only before the Director; Director after submission or HOD review
        bool inSequence = request.Stage == "HOD" ? submission.WorkflowStatus == "SUBMITTED" : ReviewableStates.Contains(submission.WorkflowStatus);
        if (!inSequence)
        {
            throw new ApiException(StatusCodes.Status409Conflict, ErrorCodes.Conflict,
                $"A {request.Stage} review is not possible while the paper is {submission.WorkflowStatus.ToLowerInvariant().Replace('_', ' ')}.");
        }

        // ! The decision applies to the exact, latest revision of this submission
        int latestVersionId = await LatestReviewVersionIdAsync(submissionId);
        int reviewedVersionId = request.ReviewedVersionId ?? latestVersionId;
        if (reviewedVersionId != latestVersionId)
        {
            throw new ApiException(StatusCodes.Status409Conflict, ErrorCodes.Conflict, "Only the latest revision of this submission can be decided. Reload the submission.");
        }

        string? feedback = string.IsNullOrWhiteSpace(request.Feedback) ? null : request.Feedback.Trim();
        if (request.Decision == "CHANGES_REQUESTED" && feedback == null)
        {
            throw new ApiException(StatusCodes.Status400BadRequest, ErrorCodes.ValidationFailed, "Request Changes needs a reason.");
        }

        if (request.Decision == "APPROVED")
        {
            List<string> unaligned = await UnalignedMappingsAsync(reviewedVersionId);
            if (unaligned.Count > 0)
            {
                Dictionary<string, string[]> errors = new Dictionary<string, string[]> { ["CLO checks"] = unaligned.ToArray() };
                throw new ApiException(StatusCodes.Status409Conflict, ErrorCodes.Conflict, "Every CLO mapping of this revision needs an ALIGNED check before approval.", errors);
            }
        }

        int reviewId = await StoredProcedure.ExecuteForIdAsync(_db, "dbo.usp_ReviewPaper",
            new SqlParameter("@ActorId", SqlDbType.Int) { Value = actor.UserId },
            new SqlParameter("@SubmissionId", SqlDbType.Int) { Value = submissionId },
            new SqlParameter("@Stage", SqlDbType.NVarChar, 40) { Value = request.Stage },
            new SqlParameter("@Decision", SqlDbType.NVarChar, 40) { Value = request.Decision },
            new SqlParameter("@Feedback", SqlDbType.NVarChar, -1) { Value = (object?)feedback ?? DBNull.Value },
            new SqlParameter("@DelegationId", SqlDbType.Int) { Value = (object?)delegationId ?? DBNull.Value },
            new SqlParameter("@ReviewedVersionId", SqlDbType.Int) { Value = reviewedVersionId });

        _logger.LogInformation("User {UserId} recorded {Stage} {Decision} for submission {SubmissionId} on version {VersionId}",
            actor.UserId, request.Stage, request.Decision, submissionId, reviewedVersionId);
        return (await GetSubmissionAsync(actor, submissionId)).Reviews.First(r => r.ReviewId == reviewId);
    }

    // * Director (or Acting Director) edits one question of the reviewed revision; a new frozen revision records editor and reason
    public async Task<DraftChangeResponse> DirectorEditAsync(ActorContext actor, int submissionId, int versionId, int paperItemId, DirectorEditRequest request)
    {
        int? delegationId = await _directorAuthority.RequireAsync(actor);
        var submission = await FindSubmissionAsync(submissionId);
        if (!ReviewableStates.Contains(submission.WorkflowStatus))
        {
            throw new ApiException(StatusCodes.Status409Conflict, ErrorCodes.Conflict, "Only a paper under review can be edited by the Director.");
        }

        if (versionId != await LatestReviewVersionIdAsync(submissionId))
        {
            throw new ApiException(StatusCodes.Status409Conflict, ErrorCodes.Conflict, "Edit the latest revision of this submission.");
        }

        var item = await _db.PaperItems.AsNoTracking()
            .Where(i => i.PaperItemId == paperItemId && i.PaperVersionId == versionId && i.Placement != Placements.Trash)
            .Select(i => new { i.Placement })
            .FirstOrDefaultAsync();
        if (item == null)
        {
            throw new ApiException(StatusCodes.Status404NotFound, ErrorCodes.NotFound, "Question not found in this revision.");
        }

        // ! The reviewed revision's token: a stale reviewer screen must reload first
        byte[] current = await _db.PaperVersions.AsNoTracking().Where(v => v.PaperVersionId == versionId).Select(v => v.RowVersion).FirstAsync();
        if (!current.SequenceEqual(PaperWorkspaceService.RowVersionBytes(request.ExpectedRowVersion)))
        {
            Dictionary<string, string[]> details = new Dictionary<string, string[]> { ["currentRowVersion"] = new[] { Convert.ToBase64String(current) } };
            throw new ApiException(StatusCodes.Status409Conflict, ErrorCodes.VersionConflict, "This revision changed. Reload it and apply your edit again.", details);
        }

        List<string> problems = await _questionValidator.ValidateAsync(submission.CourseExamId, request.Parts, request.CloMappings);
        if (problems.Count > 0)
        {
            throw new ApiException(StatusCodes.Status400BadRequest, ErrorCodes.ValidationFailed, "The question needs correction.",
                new Dictionary<string, string[]> { ["Question"] = problems.ToArray() });
        }

        Dictionary<string, object?> row = await RunForRowAsync("dbo.usp_SaveQuestion",
            new SqlParameter("@ActorId", SqlDbType.Int) { Value = actor.UserId },
            new SqlParameter("@VersionId", SqlDbType.Int) { Value = versionId },
            new SqlParameter("@ExpectedRowVersion", SqlDbType.Binary, 8) { Value = current },
            new SqlParameter("@Prompt", SqlDbType.NVarChar, -1) { Value = request.Prompt },
            new SqlParameter("@Difficulty", SqlDbType.NVarChar, 40) { Value = request.Difficulty },
            new SqlParameter("@PartsJson", SqlDbType.NVarChar, -1) { Value = JsonSerializer.Serialize(QuestionValidator.ToProcedureParts(request.Parts)) },
            new SqlParameter("@CloMappingsJson", SqlDbType.NVarChar, -1) { Value = JsonSerializer.Serialize(QuestionValidator.ToProcedureMappings(request.CloMappings)) },
            new SqlParameter("@PaperItemId", SqlDbType.Int) { Value = paperItemId },
            new SqlParameter("@Placement", SqlDbType.NVarChar, 40) { Value = item.Placement },
            new SqlParameter("@ReviewSubmissionId", SqlDbType.Int) { Value = submissionId },
            new SqlParameter("@EditReason", SqlDbType.NVarChar, 500) { Value = request.EditReason.Trim() },
            new SqlParameter("@DelegationId", SqlDbType.Int) { Value = (object?)delegationId ?? DBNull.Value });

        DraftChangeResponse response = new DraftChangeResponse
        {
            PaperVersionId = Convert.ToInt32(row["paper_version_id"]),
            PaperItemId = Convert.ToInt32(row["paper_item_id"]),
            QuestionVersionId = Convert.ToInt32(row["question_version_id"]),
            RowVersion = Convert.ToBase64String((byte[])row["row_version"]!)
        };
        _logger.LogInformation("Director-level user {UserId} edited item {ItemId}: new revision version {VersionId} for submission {SubmissionId}",
            actor.UserId, paperItemId, response.PaperVersionId, submissionId);
        return response;
    }

    // ---------- Question Viewed, feedback and Resolved ----------

    public async Task<List<QuestionReviewStatusItem>> GetQuestionStatusAsync(ActorContext actor, int versionId)
    {
        await RequireReviewerAsync(actor, versionId);
        var items = await _db.PaperItems.AsNoTracking()
            .Where(i => i.PaperVersionId == versionId && i.Placement != Placements.Trash)
            .OrderBy(i => i.Placement).ThenBy(i => i.SortOrder)
            .Select(i => new
            {
                i.PaperItemId,
                i.Placement,
                Viewed = _db.QuestionReviewViews.Where(v => v.PaperItemId == i.PaperItemId && v.ReviewerUserId == actor.UserId).Select(v => (DateTime?)v.FirstViewedAt).FirstOrDefault(),
                Open = _db.Comments.Count(c => c.PaperItemId == i.PaperItemId && c.TargetType == "QUESTION" && c.ParentCommentId == null && c.ResolvedAt == null),
                Resolved = _db.Comments.Count(c => c.PaperItemId == i.PaperItemId && c.TargetType == "QUESTION" && c.ParentCommentId == null && c.ResolvedAt != null)
            })
            .ToListAsync();

        List<QuestionReviewStatusItem> list = new List<QuestionReviewStatusItem>();
        foreach (string placement in new[] { Placements.Main, Placements.Extra })
        {
            int number = 0;
            foreach (var item in items.Where(i => i.Placement == placement))
            {
                number++;
                list.Add(new QuestionReviewStatusItem
                {
                    PaperItemId = item.PaperItemId,
                    QuestionNumber = number,
                    Placement = item.Placement,
                    ViewedAtUtc = item.Viewed == null ? null : DateTime.SpecifyKind(item.Viewed.Value, DateTimeKind.Utc),
                    OpenFeedback = item.Open,
                    ResolvedFeedback = item.Resolved
                });
            }
        }

        return list;
    }

    // * Record that this reviewer opened a question on this revision (first time only)
    public async Task<QuestionReviewStatusItem> MarkViewedAsync(ActorContext actor, int versionId, int paperItemId)
    {
        int? delegationId = await RequireReviewerAsync(actor, versionId);
        await StoredProcedure.ExecuteAsync(_db, "dbo.usp_MarkQuestionViewed",
            new SqlParameter("@ActorId", SqlDbType.Int) { Value = actor.UserId },
            new SqlParameter("@VersionId", SqlDbType.Int) { Value = versionId },
            new SqlParameter("@ItemId", SqlDbType.Int) { Value = paperItemId },
            new SqlParameter("@DelegationId", SqlDbType.Int) { Value = (object?)delegationId ?? DBNull.Value });
        return (await GetQuestionStatusAsync(actor, versionId)).First(i => i.PaperItemId == paperItemId);
    }

    public async Task<List<CommentResponse>> GetCommentsAsync(ActorContext actor, int versionId)
    {
        await _workspace.RequireReaderAsync(actor, versionId);
        List<CommentResponse> all = await _db.Comments.AsNoTracking()
            .Where(c => c.PaperVersionId == versionId)
            .OrderBy(c => c.CommentId)
            .Select(c => new CommentResponse
            {
                CommentId = c.CommentId,
                PaperItemId = c.PaperItemId,
                ParentCommentId = c.ParentCommentId,
                TargetType = c.TargetType,
                Text = c.CommentText,
                AuthorUserId = c.AuthorUserId,
                AuthorName = c.AuthorUser.FullName,
                CreatedAtUtc = DateTime.SpecifyKind(c.CreatedAt, DateTimeKind.Utc),
                ResolvedAtUtc = c.ResolvedAt == null ? null : DateTime.SpecifyKind(c.ResolvedAt.Value, DateTimeKind.Utc)
            })
            .ToListAsync();

        // ? Threads: replies under their parent
        Dictionary<int, CommentResponse> byId = all.ToDictionary(c => c.CommentId);
        List<CommentResponse> roots = new List<CommentResponse>();
        foreach (CommentResponse comment in all)
        {
            if (comment.ParentCommentId != null && byId.TryGetValue(comment.ParentCommentId.Value, out CommentResponse? parent))
            {
                parent.Replies.Add(comment);
            }
            else
            {
                roots.Add(comment);
            }
        }

        return roots;
    }

    // * Formal question feedback (reviewers only, on a submitted revision) or a reply / paper comment (the paper's staff)
    public async Task<CommentResponse> AddCommentAsync(ActorContext actor, int versionId, AddCommentRequest request)
    {
        await _workspace.RequireReaderAsync(actor, versionId);
        bool formalQuestionFeedback = request.ParentCommentId == null && request.PaperItemId != null;
        // ? Replies and whole-paper comments only need access to the paper; formal question feedback needs a reviewer
        int? delegationId = null;
        if (formalQuestionFeedback)
        {
            delegationId = await RequireReviewerAsync(actor, versionId);
        }

        int commentId = await StoredProcedure.ExecuteForIdAsync(_db, "dbo.usp_AddComment",
            new SqlParameter("@ActorId", SqlDbType.Int) { Value = actor.UserId },
            new SqlParameter("@VersionId", SqlDbType.Int) { Value = versionId },
            new SqlParameter("@Text", SqlDbType.NVarChar, -1) { Value = request.Text.Trim() },
            new SqlParameter("@PaperItemId", SqlDbType.Int) { Value = (object?)request.PaperItemId ?? DBNull.Value },
            new SqlParameter("@ParentCommentId", SqlDbType.Int) { Value = (object?)request.ParentCommentId ?? DBNull.Value },
            new SqlParameter("@DelegationId", SqlDbType.Int) { Value = (object?)delegationId ?? DBNull.Value });

        _logger.LogInformation("User {UserId} added comment {CommentId} on paper version {VersionId}", actor.UserId, commentId, versionId);

        // * Tell the people involved (setter, earlier commenters in the thread); they see a popup
        await _notifications.NotifyNewCommentAsync(commentId);
        List<CommentResponse> threads = await GetCommentsAsync(actor, versionId);
        return threads.SelectMany(t => new[] { t }.Concat(t.Replies)).First(c => c.CommentId == commentId);
    }

    // * The reviewer who wrote formal question feedback marks it resolved
    public async Task<CommentResponse> ResolveFeedbackAsync(ActorContext actor, int versionId, int commentId)
    {
        int? delegationId = await RequireReviewerAsync(actor, versionId);
        var comment = await _db.Comments.AsNoTracking()
            .Where(c => c.CommentId == commentId && c.PaperVersionId == versionId)
            .Select(c => new { c.AuthorUserId, c.TargetType, c.ParentCommentId })
            .FirstOrDefaultAsync();
        if (comment == null)
        {
            throw new ApiException(StatusCodes.Status404NotFound, ErrorCodes.NotFound, "Feedback not found on this revision.");
        }

        if (comment.AuthorUserId != actor.UserId || comment.TargetType != "QUESTION" || comment.ParentCommentId != null)
        {
            throw new ApiException(StatusCodes.Status403Forbidden, ErrorCodes.Forbidden, "Only the reviewer who wrote this question feedback can resolve it.");
        }

        await StoredProcedure.ExecuteAsync(_db, "dbo.usp_ResolveQuestionFeedback",
            new SqlParameter("@ActorId", SqlDbType.Int) { Value = actor.UserId },
            new SqlParameter("@VersionId", SqlDbType.Int) { Value = versionId },
            new SqlParameter("@CommentId", SqlDbType.Int) { Value = commentId },
            new SqlParameter("@DelegationId", SqlDbType.Int) { Value = (object?)delegationId ?? DBNull.Value });

        List<CommentResponse> threads = await GetCommentsAsync(actor, versionId);
        return threads.First(c => c.CommentId == commentId);
    }

    // ---------- Helpers ----------

    // ! A question reviewer is the course department's HOD (active HOD role) or the Director / an Acting Director.
    // ? Returns the delegation id the procedures need for an Acting Director.
    private async Task<int?> RequireReviewerAsync(ActorContext actor, int versionId)
    {
        var version = await _db.PaperVersions.AsNoTracking()
            .Where(v => v.PaperVersionId == versionId)
            .Select(v => new { v.Paper.CourseExam.Offering.LeadDepartmentId, InReview = _db.PaperReviewVersions.Any(r => r.PaperVersionId == v.PaperVersionId) })
            .FirstOrDefaultAsync();
        if (version == null)
        {
            throw new ApiException(StatusCodes.Status404NotFound, ErrorCodes.NotFound, "Paper version not found.");
        }

        if (!version.InReview)
        {
            throw new ApiException(StatusCodes.Status409Conflict, ErrorCodes.Conflict, "Review tracking applies to submitted revisions only.");
        }

        if (actor.IsRole(RoleCodes.Hod) && (actor.DepartmentId == null || actor.DepartmentId == version.LeadDepartmentId))
        {
            return null;
        }

        return await _directorAuthority.RequireAsync(actor);
    }

    private static void RequireHodOf(ActorContext actor, int departmentId)
    {
        if (!actor.IsRole(RoleCodes.Hod) || (actor.DepartmentId != null && actor.DepartmentId != departmentId))
        {
            throw new ApiException(StatusCodes.Status403Forbidden, ErrorCodes.Forbidden, "Only the HOD of this course's department can give the HOD review.");
        }
    }

    private async Task<int> LatestReviewVersionIdAsync(int submissionId)
    {
        return await _db.PaperReviewVersions.AsNoTracking()
            .Where(r => r.SubmissionId == submissionId)
            .MaxAsync(r => r.PaperVersionId);
    }

    private async Task<List<string>> UnalignedMappingsAsync(int versionId)
    {
        return await _db.PaperItems.AsNoTracking()
            .Where(i => i.PaperVersionId == versionId && i.Placement == Placements.Main)
            .SelectMany(i => _db.CloMappings.Where(m => m.QuestionVersionId == i.QuestionVersionId)
                .Select(m => new
                {
                    i.SortOrder,
                    m.ExamClo.Clo.CloCode,
                    Status = _db.VwLatestClochecks.Where(c => c.MappingId == m.MappingId).Select(c => c.CheckStatus).FirstOrDefault()
                }))
            .Where(x => x.Status == null || x.Status != "ALIGNED")
            .OrderBy(x => x.SortOrder)
            .Select(x => x.CloCode + " mapping of the question at position " + x.SortOrder + " is " + (x.Status ?? "not checked yet"))
            .ToListAsync();
    }

    private async Task<SubmissionInfo> FindSubmissionAsync(int submissionId)
    {
        SubmissionInfo? submission = await _db.PaperSubmissions.AsNoTracking()
            .Where(s => s.SubmissionId == submissionId && s.PaperVersion.Paper.DeletedAt == null)
            .Select(s => new SubmissionInfo
            {
                SubmissionId = s.SubmissionId,
                SubmissionNumber = s.SubmissionNumber,
                PaperVersionId = s.PaperVersionId,
                PaperId = s.PaperVersion.PaperId,
                WorkflowStatus = s.PaperVersion.Paper.WorkflowStatus,
                CourseExamId = s.PaperVersion.Paper.CourseExamId,
                LeadDepartmentId = s.PaperVersion.Paper.CourseExam.Offering.LeadDepartmentId,
                CourseCode = s.PaperVersion.Paper.CourseExam.Offering.Course.CourseCode,
                ExamType = s.PaperVersion.Paper.CourseExam.ExamCycle.ExamType,
                SubmittedAt = s.SubmittedAt,
                SubmittedBy = s.SubmittedByUser.FullName
            })
            .FirstOrDefaultAsync();
        if (submission == null)
        {
            throw new ApiException(StatusCodes.Status404NotFound, ErrorCodes.NotFound, "Submission not found.");
        }

        return submission;
    }

    private async Task<Dictionary<string, object?>> RunForRowAsync(string procedureName, params SqlParameter[] parameters)
    {
        Dictionary<string, object?> row = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        var connection = _db.Database.GetDbConnection();
        await _db.Database.OpenConnectionAsync();
        try
        {
            using var command = connection.CreateCommand();
            command.CommandText = procedureName;
            command.CommandType = CommandType.StoredProcedure;
            command.Parameters.AddRange(parameters);
            using var reader = await command.ExecuteReaderAsync();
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
        finally
        {
            await _db.Database.CloseConnectionAsync();
        }

        return row;
    }

    private class SubmissionInfo
    {
        public int SubmissionId { get; set; }
        public int SubmissionNumber { get; set; }
        public int PaperVersionId { get; set; }
        public int PaperId { get; set; }
        public string WorkflowStatus { get; set; } = "";
        public int CourseExamId { get; set; }
        public int LeadDepartmentId { get; set; }
        public string CourseCode { get; set; } = "";
        public string ExamType { get; set; } = "";
        public DateTime SubmittedAt { get; set; }
        public string SubmittedBy { get; set; } = "";
    }
}
