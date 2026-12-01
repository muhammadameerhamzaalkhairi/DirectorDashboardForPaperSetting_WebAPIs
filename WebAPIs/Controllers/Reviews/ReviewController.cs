using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WebAPIs.Errors;
using WebAPIs.Models.Auth;
using WebAPIs.Models.Reviews;
using WebAPIs.Models.Workspace;
using WebAPIs.Services.Auth;
using WebAPIs.Services.Reviews;

namespace WebAPIs.Controllers.Reviews;

// * Review of submitted papers: queue, decisions, Director edits, Viewed, feedback and Resolved
// ? A teacher with an active Acting Director delegation reaches the Director actions from their own role
[ApiController]
[Authorize(Roles = RoleCodes.Teacher + "," + RoleCodes.Hod + "," + RoleCodes.Director)]
public class ReviewController : ControllerBase
{
    private readonly ReviewService _reviews;

    public ReviewController(ReviewService reviews)
    {
        _reviews = reviews;
    }

    // * GET /api/reviews/queue
    [HttpGet("api/reviews/queue")]
    [ProducesResponseType<List<ReviewQueueItem>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetQueue()
    {
        return Ok(await _reviews.GetQueueAsync(ActorContext.From(User)));
    }

    // * GET /api/submissions/{submissionId}: revisions under review and every decision
    [HttpGet("api/submissions/{submissionId:int:min(1)}")]
    [ProducesResponseType<SubmissionDetailResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSubmission(int submissionId)
    {
        return Ok(await _reviews.GetSubmissionAsync(ActorContext.From(User), submissionId));
    }

    // * POST /api/submissions/{submissionId}/reviews {stage, decision, feedback, reviewedVersionId}
    [HttpPost("api/submissions/{submissionId:int:min(1)}/reviews")]
    [ProducesResponseType<ReviewRecordResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Decide(int submissionId, [FromBody] ReviewDecisionRequest request)
    {
        return Ok(await _reviews.DecideAsync(ActorContext.From(User), submissionId, request));
    }

    // * PUT /api/submissions/{submissionId}/versions/{versionId}/questions/{paperItemId}: Director edit (new revision)
    [HttpPut("api/submissions/{submissionId:int:min(1)}/versions/{versionId:int:min(1)}/questions/{paperItemId:int:min(1)}")]
    [ProducesResponseType<DraftChangeResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> DirectorEdit(int submissionId, int versionId, int paperItemId, [FromBody] DirectorEditRequest request)
    {
        return Ok(await _reviews.DirectorEditAsync(ActorContext.From(User), submissionId, versionId, paperItemId, request));
    }

    // * GET /api/paper-versions/{versionId}/review-status: this reviewer's Viewed marks and feedback counts
    [HttpGet("api/paper-versions/{versionId:int:min(1)}/review-status")]
    [ProducesResponseType<List<QuestionReviewStatusItem>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetReviewStatus(int versionId)
    {
        return Ok(await _reviews.GetQuestionStatusAsync(ActorContext.From(User), versionId));
    }

    // * POST /api/paper-versions/{versionId}/items/{paperItemId}/viewed
    [HttpPost("api/paper-versions/{versionId:int:min(1)}/items/{paperItemId:int:min(1)}/viewed")]
    [ProducesResponseType<QuestionReviewStatusItem>(StatusCodes.Status200OK)]
    public async Task<IActionResult> MarkViewed(int versionId, int paperItemId)
    {
        return Ok(await _reviews.MarkViewedAsync(ActorContext.From(User), versionId, paperItemId));
    }

    // * GET /api/paper-versions/{versionId}/comments (threads)
    [HttpGet("api/paper-versions/{versionId:int:min(1)}/comments")]
    [ProducesResponseType<List<CommentResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetComments(int versionId)
    {
        return Ok(await _reviews.GetCommentsAsync(ActorContext.From(User), versionId));
    }

    // * POST /api/paper-versions/{versionId}/comments
    [HttpPost("api/paper-versions/{versionId:int:min(1)}/comments")]
    [ProducesResponseType<CommentResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> AddComment(int versionId, [FromBody] AddCommentRequest request)
    {
        return Ok(await _reviews.AddCommentAsync(ActorContext.From(User), versionId, request));
    }

    // * POST /api/paper-versions/{versionId}/comments/{commentId}/resolve
    [HttpPost("api/paper-versions/{versionId:int:min(1)}/comments/{commentId:int:min(1)}/resolve")]
    [ProducesResponseType<CommentResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Resolve(int versionId, int commentId)
    {
        return Ok(await _reviews.ResolveFeedbackAsync(ActorContext.From(User), versionId, commentId));
    }
}
