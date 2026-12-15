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

        // ORIGINAL LINQ (kept for reference)
        // var papers = await _db.Papers.AsNoTracking()
        //     .Where(p => p.DeletedAt == null && (isDirector ? ReviewableStates.Contains(p.WorkflowStatus) : p.WorkflowStatus == "SUBMITTED"))
        //     .Where(p => isDirector || actor.DepartmentId == null || p.CourseExam.Offering.LeadDepartmentId == actor.DepartmentId)
        //     .Select(p => new
        //     {
        //         p.PaperId,
        //         p.WorkflowStatus,
        //         p.CourseExam.Offering.Course.CourseCode,
        //         p.CourseExam.Offering.Course.CourseTitle,
        //         p.CourseExam.ExamCycle.ExamType,
        //         Submission = _db.PaperSubmissions.Where(s => s.PaperVersion.PaperId == p.PaperId).OrderByDescending(s => s.SubmissionId)
        //             .Select(s => new { s.SubmissionId, s.SubmittedAt }).FirstOrDefault(),
        //         Setter = _db.PaperAssignments.Where(a => a.PaperId == p.PaperId && a.EndedAt == null).Select(a => a.SetterUser.FullName).FirstOrDefault()
        //     })
        //     .ToListAsync();
        // * Director: SUBMITTED and HOD_REVIEWED. HOD: SUBMITTED only, limited to their department if they have one.
        int directorFlag = isDirector ? 1 : 0;
        int departmentFilterFlag = !isDirector && actor.DepartmentId != null ? 1 : 0;
        int departmentId = actor.DepartmentId ?? 0;
        List<QueuePaperRow> papers = await _db.Database
            .SqlQuery<QueuePaperRow>($@"
                SELECT
                    p.paper_id AS PaperId,
                    p.workflow_status AS WorkflowStatus,
                    c.course_code AS CourseCode,
                    c.course_title AS CourseTitle,
                    cycle.exam_type AS ExamType,
                    latest.submission_id AS SubmissionId,
                    latest.submitted_at AS SubmittedAt,
                    (SELECT TOP (1) u.full_name
                        FROM dbo.PAPER_ASSIGNMENT AS a
                        INNER JOIN dbo.APP_USER AS u ON u.user_id = a.setter_user_id
                        WHERE a.paper_id = p.paper_id AND a.ended_at IS NULL) AS Setter
                FROM dbo.PAPER AS p
                INNER JOIN dbo.COURSE_EXAM AS ce ON ce.course_exam_id = p.course_exam_id
                INNER JOIN dbo.COURSE_OFFERING AS o ON o.offering_id = ce.offering_id
                INNER JOIN dbo.COURSE AS c ON c.course_id = o.course_id
                INNER JOIN dbo.EXAM_CYCLE AS cycle ON cycle.exam_cycle_id = ce.exam_cycle_id
                LEFT JOIN (
                    SELECT s.submission_id, s.submitted_at, v.paper_id,
                        ROW_NUMBER() OVER (PARTITION BY v.paper_id ORDER BY s.submission_id DESC) AS row_no
                    FROM dbo.PAPER_SUBMISSION AS s
                    INNER JOIN dbo.PAPER_VERSION AS v ON v.paper_version_id = s.paper_version_id
                ) AS latest ON latest.paper_id = p.paper_id AND latest.row_no = 1
                WHERE p.deleted_at IS NULL
                    AND (
                        ({directorFlag} = 1 AND p.workflow_status IN (N'SUBMITTED', N'HOD_REVIEWED'))
                        OR ({directorFlag} = 0 AND p.workflow_status = N'SUBMITTED')
                    )
                    AND ({departmentFilterFlag} = 0 OR o.lead_department_id = {departmentId})")
            .ToListAsync();

        List<ReviewQueueItem> queue = new List<ReviewQueueItem>();
        foreach (QueuePaperRow paper in papers.Where(p => p.SubmissionId != null))
        {
            int latestVersion = await LatestReviewVersionIdAsync(paper.SubmissionId!.Value);
            // ORIGINAL LINQ (kept for reference)
            // int revision = await _db.PaperVersions.AsNoTracking().Where(v => v.PaperVersionId == latestVersion).Select(v => v.RevisionNumber).FirstAsync();
            List<int> revisions = await _db.Database
                .SqlQuery<int>($@"SELECT TOP (1) revision_number AS Value FROM dbo.PAPER_VERSION WHERE paper_version_id = {latestVersion}")
                .ToListAsync();
            int revision = revisions.First();
            queue.Add(new ReviewQueueItem
            {
                PaperId = paper.PaperId,
                SubmissionId = paper.SubmissionId.Value,
                PaperVersionId = latestVersion,
                RevisionNumber = revision,
                CourseCode = paper.CourseCode,
                CourseTitle = paper.CourseTitle,
                ExamType = paper.ExamType,
                PaperStatus = paper.WorkflowStatus,
                SetterName = paper.Setter ?? "",
                SubmittedAtUtc = DateTime.SpecifyKind(paper.SubmittedAt!.Value, DateTimeKind.Utc)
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
        // ORIGINAL LINQ (kept for reference)
        // detail.Versions = await _db.PaperReviewVersions.AsNoTracking()
        //     .Where(r => r.SubmissionId == submissionId)
        //     .OrderBy(r => r.PaperVersion.RevisionNumber)
        //     .Select(r => new ReviewVersionResponse
        //     {
        //         PaperVersionId = r.PaperVersionId,
        //         RevisionNumber = r.PaperVersion.RevisionNumber,
        //         CreatedBy = r.PaperVersion.CreatedByUser.FullName,
        //         RevisionReason = r.PaperVersion.RevisionReason,
        //         CreatedAtUtc = DateTime.SpecifyKind(r.PaperVersion.CreatedAt, DateTimeKind.Utc)
        //     })
        //     .ToListAsync();
        detail.Versions = await _db.Database
            .SqlQuery<ReviewVersionResponse>($@"
                SELECT
                    r.paper_version_id AS PaperVersionId,
                    v.revision_number AS RevisionNumber,
                    u.full_name AS CreatedBy,
                    v.revision_reason AS RevisionReason,
                    v.created_at AS CreatedAtUtc
                FROM dbo.PAPER_REVIEW_VERSION AS r
                INNER JOIN dbo.PAPER_VERSION AS v ON v.paper_version_id = r.paper_version_id
                INNER JOIN dbo.APP_USER AS u ON u.user_id = v.created_by_user_id
                WHERE r.submission_id = {submissionId}
                ORDER BY v.revision_number")
            .ToListAsync();
        foreach (ReviewVersionResponse version in detail.Versions)
        {
            version.CreatedAtUtc = DateTime.SpecifyKind(version.CreatedAtUtc, DateTimeKind.Utc);
        }

        detail.LatestReviewVersionId = detail.Versions.Last().PaperVersionId;
        // ORIGINAL LINQ (kept for reference)
        // detail.Reviews = await _db.Reviews.AsNoTracking()
        //     .Where(r => r.SubmissionId == submissionId)
        //     .OrderBy(r => r.ReviewId)
        //     .Select(r => new ReviewRecordResponse
        //     {
        //         ReviewId = r.ReviewId,
        //         Stage = r.ReviewStage,
        //         Decision = r.Decision,
        //         Feedback = r.Feedback,
        //         ReviewedVersionId = r.ReviewedVersionId,
        //         ReviewedRevisionNumber = r.ReviewedVersion.RevisionNumber,
        //         ReviewerName = r.ReviewerUser.FullName,
        //         DelegationId = r.DelegationId,
        //         ReviewedAtUtc = DateTime.SpecifyKind(r.ReviewedAt, DateTimeKind.Utc)
        //     })
        //     .ToListAsync();
        detail.Reviews = await _db.Database
            .SqlQuery<ReviewRecordResponse>($@"
                SELECT
                    r.review_id AS ReviewId,
                    r.review_stage AS Stage,
                    r.decision AS Decision,
                    r.feedback AS Feedback,
                    r.reviewed_version_id AS ReviewedVersionId,
                    v.revision_number AS ReviewedRevisionNumber,
                    u.full_name AS ReviewerName,
                    r.delegation_id AS DelegationId,
                    r.reviewed_at AS ReviewedAtUtc
                FROM dbo.REVIEW AS r
                INNER JOIN dbo.PAPER_VERSION AS v ON v.paper_version_id = r.reviewed_version_id
                INNER JOIN dbo.APP_USER AS u ON u.user_id = r.reviewer_user_id
                WHERE r.submission_id = {submissionId}
                ORDER BY r.review_id")
            .ToListAsync();
        foreach (ReviewRecordResponse review in detail.Reviews)
        {
            review.ReviewedAtUtc = DateTime.SpecifyKind(review.ReviewedAtUtc, DateTimeKind.Utc);
        }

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

        // ORIGINAL LINQ (kept for reference)
        // var item = await _db.PaperItems.AsNoTracking()
        //     .Where(i => i.PaperItemId == paperItemId && i.PaperVersionId == versionId && i.Placement != Placements.Trash)
        //     .Select(i => new { i.Placement })
        //     .FirstOrDefaultAsync();
        List<EditedPlacementRow> itemRows = await _db.Database
            .SqlQuery<EditedPlacementRow>($@"
                SELECT TOP (1) placement AS Placement
                FROM dbo.PAPER_ITEM
                WHERE paper_item_id = {paperItemId} AND paper_version_id = {versionId} AND placement <> N'TRASH'")
            .ToListAsync();
        EditedPlacementRow? item = itemRows.Count > 0 ? itemRows[0] : null;
        if (item == null)
        {
            throw new ApiException(StatusCodes.Status404NotFound, ErrorCodes.NotFound, "Question not found in this revision.");
        }

        // ! The reviewed revision's token: a stale reviewer screen must reload first
        // ORIGINAL LINQ (kept for reference)
        // byte[] current = await _db.PaperVersions.AsNoTracking().Where(v => v.PaperVersionId == versionId).Select(v => v.RowVersion).FirstAsync();
        List<ReviewedTokenRow> tokenRows = await _db.Database
            .SqlQuery<ReviewedTokenRow>($@"
                SELECT TOP (1) row_version AS RowVersion
                FROM dbo.PAPER_VERSION
                WHERE paper_version_id = {versionId}")
            .ToListAsync();
        byte[] current = tokenRows.First().RowVersion;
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
        // ORIGINAL LINQ (kept for reference)
        // var items = await _db.PaperItems.AsNoTracking()
        //     .Where(i => i.PaperVersionId == versionId && i.Placement != Placements.Trash)
        //     .OrderBy(i => i.Placement).ThenBy(i => i.SortOrder)
        //     .Select(i => new
        //     {
        //         i.PaperItemId,
        //         i.Placement,
        //         Viewed = _db.QuestionReviewViews.Where(v => v.PaperItemId == i.PaperItemId && v.ReviewerUserId == actor.UserId).Select(v => (DateTime?)v.FirstViewedAt).FirstOrDefault(),
        //         Open = _db.Comments.Count(c => c.PaperItemId == i.PaperItemId && c.TargetType == "QUESTION" && c.ParentCommentId == null && c.ResolvedAt == null),
        //         Resolved = _db.Comments.Count(c => c.PaperItemId == i.PaperItemId && c.TargetType == "QUESTION" && c.ParentCommentId == null && c.ResolvedAt != null)
        //     })
        //     .ToListAsync();
        List<QuestionStatusRow> items = await _db.Database
            .SqlQuery<QuestionStatusRow>($@"
                SELECT
                    i.paper_item_id AS PaperItemId,
                    i.placement AS Placement,
                    (SELECT TOP (1) w.first_viewed_at
                        FROM dbo.QUESTION_REVIEW_VIEW AS w
                        WHERE w.paper_item_id = i.paper_item_id AND w.reviewer_user_id = {actor.UserId}) AS Viewed,
                    (SELECT COUNT(*)
                        FROM dbo.COMMENT AS c
                        WHERE c.paper_item_id = i.paper_item_id AND c.target_type = N'QUESTION'
                            AND c.parent_comment_id IS NULL AND c.resolved_at IS NULL) AS [Open],
                    (SELECT COUNT(*)
                        FROM dbo.COMMENT AS c
                        WHERE c.paper_item_id = i.paper_item_id AND c.target_type = N'QUESTION'
                            AND c.parent_comment_id IS NULL AND c.resolved_at IS NOT NULL) AS Resolved
                FROM dbo.PAPER_ITEM AS i
                WHERE i.paper_version_id = {versionId} AND i.placement <> N'TRASH'
                ORDER BY i.placement, i.sort_order")
            .ToListAsync();

        List<QuestionReviewStatusItem> list = new List<QuestionReviewStatusItem>();
        foreach (string placement in new[] { Placements.Main, Placements.Extra })
        {
            int number = 0;
            foreach (QuestionStatusRow item in items.Where(i => i.Placement == placement))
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
        // ORIGINAL LINQ (kept for reference)
        // List<CommentResponse> all = await _db.Comments.AsNoTracking()
        //     .Where(c => c.PaperVersionId == versionId)
        //     .OrderBy(c => c.CommentId)
        //     .Select(c => new CommentResponse
        //     {
        //         CommentId = c.CommentId,
        //         PaperItemId = c.PaperItemId,
        //         ParentCommentId = c.ParentCommentId,
        //         TargetType = c.TargetType,
        //         Text = c.CommentText,
        //         AuthorUserId = c.AuthorUserId,
        //         AuthorName = c.AuthorUser.FullName,
        //         CreatedAtUtc = DateTime.SpecifyKind(c.CreatedAt, DateTimeKind.Utc),
        //         ResolvedAtUtc = c.ResolvedAt == null ? null : DateTime.SpecifyKind(c.ResolvedAt.Value, DateTimeKind.Utc)
        //     })
        //     .ToListAsync();
        List<CommentRow> rows = await _db.Database
            .SqlQuery<CommentRow>($@"
                SELECT
                    c.comment_id AS CommentId,
                    c.paper_item_id AS PaperItemId,
                    c.parent_comment_id AS ParentCommentId,
                    c.target_type AS TargetType,
                    c.comment_text AS CommentText,
                    c.author_user_id AS AuthorUserId,
                    u.full_name AS AuthorName,
                    c.created_at AS CreatedAt,
                    c.resolved_at AS ResolvedAt
                FROM dbo.COMMENT AS c
                INNER JOIN dbo.APP_USER AS u ON u.user_id = c.author_user_id
                WHERE c.paper_version_id = {versionId}
                ORDER BY c.comment_id")
            .ToListAsync();
        List<CommentResponse> all = rows.Select(c => new CommentResponse
        {
            CommentId = c.CommentId,
            PaperItemId = c.PaperItemId,
            ParentCommentId = c.ParentCommentId,
            TargetType = c.TargetType,
            Text = c.CommentText,
            AuthorUserId = c.AuthorUserId,
            AuthorName = c.AuthorName,
            CreatedAtUtc = DateTime.SpecifyKind(c.CreatedAt, DateTimeKind.Utc),
            ResolvedAtUtc = c.ResolvedAt == null ? null : DateTime.SpecifyKind(c.ResolvedAt.Value, DateTimeKind.Utc)
        }).ToList();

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
        // ORIGINAL LINQ (kept for reference)
        // var comment = await _db.Comments.AsNoTracking()
        //     .Where(c => c.CommentId == commentId && c.PaperVersionId == versionId)
        //     .Select(c => new { c.AuthorUserId, c.TargetType, c.ParentCommentId })
        //     .FirstOrDefaultAsync();
        List<FeedbackRow> feedbackRows = await _db.Database
            .SqlQuery<FeedbackRow>($@"
                SELECT TOP (1) author_user_id AS AuthorUserId, target_type AS TargetType, parent_comment_id AS ParentCommentId
                FROM dbo.COMMENT
                WHERE comment_id = {commentId} AND paper_version_id = {versionId}")
            .ToListAsync();
        FeedbackRow? comment = feedbackRows.Count > 0 ? feedbackRows[0] : null;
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
        // ORIGINAL LINQ (kept for reference)
        // var version = await _db.PaperVersions.AsNoTracking()
        //     .Where(v => v.PaperVersionId == versionId)
        //     .Select(v => new { v.Paper.CourseExam.Offering.LeadDepartmentId, InReview = _db.PaperReviewVersions.Any(r => r.PaperVersionId == v.PaperVersionId) })
        //     .FirstOrDefaultAsync();
        List<ReviewerVersionRow> versionRows = await _db.Database
            .SqlQuery<ReviewerVersionRow>($@"
                SELECT TOP (1)
                    o.lead_department_id AS LeadDepartmentId,
                    CAST(CASE WHEN EXISTS (
                        SELECT 1 FROM dbo.PAPER_REVIEW_VERSION AS r WHERE r.paper_version_id = v.paper_version_id
                    ) THEN 1 ELSE 0 END AS bit) AS InReview
                FROM dbo.PAPER_VERSION AS v
                INNER JOIN dbo.PAPER AS p ON p.paper_id = v.paper_id
                INNER JOIN dbo.COURSE_EXAM AS ce ON ce.course_exam_id = p.course_exam_id
                INNER JOIN dbo.COURSE_OFFERING AS o ON o.offering_id = ce.offering_id
                WHERE v.paper_version_id = {versionId}")
            .ToListAsync();
        ReviewerVersionRow? version = versionRows.Count > 0 ? versionRows[0] : null;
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
        // ORIGINAL LINQ (kept for reference)
        // return await _db.PaperReviewVersions.AsNoTracking()
        //     .Where(r => r.SubmissionId == submissionId)
        //     .MaxAsync(r => r.PaperVersionId);
        // ? MAX of no rows is NULL; like MaxAsync, that is an error here
        List<int?> maxRows = await _db.Database
            .SqlQuery<int?>($@"SELECT MAX(paper_version_id) AS Value FROM dbo.PAPER_REVIEW_VERSION WHERE submission_id = {submissionId}")
            .ToListAsync();
        return maxRows[0] ?? throw new InvalidOperationException("Sequence contains no elements.");
    }

    private async Task<List<string>> UnalignedMappingsAsync(int versionId)
    {
        // ORIGINAL LINQ (kept for reference)
        // return await _db.PaperItems.AsNoTracking()
        //     .Where(i => i.PaperVersionId == versionId && i.Placement == Placements.Main)
        //     .SelectMany(i => _db.CloMappings.Where(m => m.QuestionVersionId == i.QuestionVersionId)
        //         .Select(m => new
        //         {
        //             i.SortOrder,
        //             m.ExamClo.Clo.CloCode,
        //             Status = _db.VwLatestClochecks.Where(c => c.MappingId == m.MappingId).Select(c => c.CheckStatus).FirstOrDefault()
        //         }))
        //     .Where(x => x.Status == null || x.Status != "ALIGNED")
        //     .OrderBy(x => x.SortOrder)
        //     .Select(x => x.CloCode + " mapping of the question at position " + x.SortOrder + " is " + (x.Status ?? "not checked yet"))
        //     .ToListAsync();
        return await _db.Database
            .SqlQuery<string>($@"
                SELECT mapping.CloCode + N' mapping of the question at position ' + CAST(mapping.SortOrder AS nvarchar(max))
                    + N' is ' + COALESCE(mapping.Status, N'not checked yet') AS Value
                FROM dbo.PAPER_ITEM AS i
                CROSS APPLY (
                    SELECT
                        i.sort_order AS SortOrder,
                        c.clo_code AS CloCode,
                        (SELECT TOP (1) k.check_status FROM dbo.vw_LatestCLOCheck AS k WHERE k.mapping_id = m.mapping_id) AS Status
                    FROM dbo.CLO_MAPPING AS m
                    INNER JOIN dbo.EXAM_CLO AS e ON e.exam_clo_id = m.exam_clo_id
                    INNER JOIN dbo.CLO AS c ON c.clo_id = e.clo_id
                    WHERE m.question_version_id = i.question_version_id
                ) AS mapping
                WHERE i.paper_version_id = {versionId} AND i.placement = N'MAIN'
                    AND (mapping.Status IS NULL OR mapping.Status <> N'ALIGNED')
                ORDER BY mapping.SortOrder")
            .ToListAsync();
    }

    private async Task<SubmissionInfo> FindSubmissionAsync(int submissionId)
    {
        // ORIGINAL LINQ (kept for reference)
        // SubmissionInfo? submission = await _db.PaperSubmissions.AsNoTracking()
        //     .Where(s => s.SubmissionId == submissionId && s.PaperVersion.Paper.DeletedAt == null)
        //     .Select(s => new SubmissionInfo
        //     {
        //         SubmissionId = s.SubmissionId,
        //         SubmissionNumber = s.SubmissionNumber,
        //         PaperVersionId = s.PaperVersionId,
        //         PaperId = s.PaperVersion.PaperId,
        //         WorkflowStatus = s.PaperVersion.Paper.WorkflowStatus,
        //         CourseExamId = s.PaperVersion.Paper.CourseExamId,
        //         LeadDepartmentId = s.PaperVersion.Paper.CourseExam.Offering.LeadDepartmentId,
        //         CourseCode = s.PaperVersion.Paper.CourseExam.Offering.Course.CourseCode,
        //         ExamType = s.PaperVersion.Paper.CourseExam.ExamCycle.ExamType,
        //         SubmittedAt = s.SubmittedAt,
        //         SubmittedBy = s.SubmittedByUser.FullName
        //     })
        //     .FirstOrDefaultAsync();
        List<SubmissionInfo> submissionRows = await _db.Database
            .SqlQuery<SubmissionInfo>($@"
                SELECT TOP (1)
                    s.submission_id AS SubmissionId,
                    s.submission_number AS SubmissionNumber,
                    s.paper_version_id AS PaperVersionId,
                    v.paper_id AS PaperId,
                    p.workflow_status AS WorkflowStatus,
                    p.course_exam_id AS CourseExamId,
                    o.lead_department_id AS LeadDepartmentId,
                    c.course_code AS CourseCode,
                    cycle.exam_type AS ExamType,
                    s.submitted_at AS SubmittedAt,
                    u.full_name AS SubmittedBy
                FROM dbo.PAPER_SUBMISSION AS s
                INNER JOIN dbo.PAPER_VERSION AS v ON v.paper_version_id = s.paper_version_id
                INNER JOIN dbo.PAPER AS p ON p.paper_id = v.paper_id
                INNER JOIN dbo.COURSE_EXAM AS ce ON ce.course_exam_id = p.course_exam_id
                INNER JOIN dbo.COURSE_OFFERING AS o ON o.offering_id = ce.offering_id
                INNER JOIN dbo.COURSE AS c ON c.course_id = o.course_id
                INNER JOIN dbo.EXAM_CYCLE AS cycle ON cycle.exam_cycle_id = ce.exam_cycle_id
                INNER JOIN dbo.APP_USER AS u ON u.user_id = s.submitted_by_user_id
                WHERE s.submission_id = {submissionId} AND p.deleted_at IS NULL")
            .ToListAsync();
        SubmissionInfo? submission = submissionRows.Count > 0 ? submissionRows[0] : null;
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

    // * Rows returned by the raw SQL of the read methods
    private class QueuePaperRow
    {
        public int PaperId { get; set; }

        public string WorkflowStatus { get; set; } = null!;

        public string CourseCode { get; set; } = null!;

        public string CourseTitle { get; set; } = null!;

        public string ExamType { get; set; } = null!;

        public int? SubmissionId { get; set; }

        public DateTime? SubmittedAt { get; set; }

        public string? Setter { get; set; }
    }

    private class QuestionStatusRow
    {
        public int PaperItemId { get; set; }

        public string Placement { get; set; } = null!;

        public DateTime? Viewed { get; set; }

        public int Open { get; set; }

        public int Resolved { get; set; }
    }

    private class CommentRow
    {
        public int CommentId { get; set; }

        public int? PaperItemId { get; set; }

        public int? ParentCommentId { get; set; }

        public string TargetType { get; set; } = null!;

        public string CommentText { get; set; } = null!;

        public int AuthorUserId { get; set; }

        public string AuthorName { get; set; } = null!;

        public DateTime CreatedAt { get; set; }

        public DateTime? ResolvedAt { get; set; }
    }

    private class ReviewerVersionRow
    {
        public int LeadDepartmentId { get; set; }

        public bool InReview { get; set; }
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

    // * Where the question the Director is editing sits
    private class EditedPlacementRow
    {
        public string Placement { get; set; } = null!;
    }

    // * The token of the reviewed revision
    private class ReviewedTokenRow
    {
        public byte[] RowVersion { get; set; } = null!;
    }

    // * The feedback being resolved
    private class FeedbackRow
    {
        public int AuthorUserId { get; set; }

        public string TargetType { get; set; } = null!;

        public int? ParentCommentId { get; set; }
    }
}
