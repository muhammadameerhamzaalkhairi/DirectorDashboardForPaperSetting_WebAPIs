using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WebAPIs.Errors;
using WebAPIs.Models.Auth;
using WebAPIs.Models.Reviews;
using WebAPIs.Services.Auth;
using WebAPIs.Services.Reviews;

namespace WebAPIs.Controllers.Reviews;

// * Pre-submit checklist, submission, HOD CLO checks and deadline changes
[ApiController]
[Authorize(Roles = RoleCodes.Teacher + "," + RoleCodes.Hod + "," + RoleCodes.Director)]
public class SubmissionController : ControllerBase
{
    private readonly SubmissionService _submissions;

    public SubmissionController(SubmissionService submissions)
    {
        _submissions = submissions;
    }

    // * GET /api/paper-versions/{versionId}/submission-checklist
    [HttpGet("api/paper-versions/{versionId:int:min(1)}/submission-checklist")]
    [ProducesResponseType<SubmissionChecklistResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetChecklist(int versionId)
    {
        return Ok(await _submissions.GetChecklistAsync(ActorContext.From(User), versionId));
    }

    // * POST /api/paper-versions/{versionId}/submit (setter; 409 SUBMISSION_BLOCKED lists what is missing)
    [HttpPost("api/paper-versions/{versionId:int:min(1)}/submit")]
    [ProducesResponseType<SubmissionResultResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Submit(int versionId, [FromBody] SubmitPaperRequest request)
    {
        return Ok(await _submissions.SubmitAsync(ActorContext.From(User), versionId, request));
    }

    // * GET /api/paper-versions/{versionId}/clo-checks: every CLO mapping with its latest check
    [HttpGet("api/paper-versions/{versionId:int:min(1)}/clo-checks")]
    [ProducesResponseType<List<CloCheckResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetCloChecks(int versionId)
    {
        return Ok(await _submissions.GetCloChecksAsync(ActorContext.From(User), versionId));
    }

    // * POST /api/clo-mappings/{mappingId}/checks (HOD of the course's department)
    [HttpPost("api/clo-mappings/{mappingId:int:min(1)}/checks")]
    [ProducesResponseType<CloCheckResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> RecordCloCheck(int mappingId, [FromBody] RecordCloCheckRequest request)
    {
        return Ok(await _submissions.RecordCloCheckAsync(ActorContext.From(User), mappingId, request));
    }

    // * POST /api/papers/{paperId}/deadline-extensions (Director or Acting Director)
    [HttpPost("api/papers/{paperId:int:min(1)}/deadline-extensions")]
    [ProducesResponseType<DeadlineChangeResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ExtendDeadline(int paperId, [FromBody] ExtendDeadlineRequest request)
    {
        return Ok(await _submissions.ExtendDeadlineAsync(ActorContext.From(User), paperId, request));
    }

    // * GET /api/papers/{paperId}/deadline-extensions
    [HttpGet("api/papers/{paperId:int:min(1)}/deadline-extensions")]
    [ProducesResponseType<List<DeadlineChangeResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetDeadlineHistory(int paperId)
    {
        return Ok(await _submissions.GetDeadlineHistoryAsync(ActorContext.From(User), paperId));
    }
}
