using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WebAPIs.Errors;
using WebAPIs.Models.Auth;
using WebAPIs.Models.Similarity;
using WebAPIs.Services.Auth;
using WebAPIs.Services.Similarity;

namespace WebAPIs.Controllers.Workspace;

// * Similarity of a draft to approved past papers (exact, or similar in wording or meaning)
// ? Anyone who can read the draft may run and read checks
[ApiController]
[Authorize(Roles = RoleCodes.Teacher + "," + RoleCodes.Hod + "," + RoleCodes.Director)]
public class SimilarityController : ControllerBase
{
    private readonly SimilarityService _similarity;

    public SimilarityController(SimilarityService similarity)
    {
        _similarity = similarity;
    }

    // * POST /api/paper-versions/{versionId}/similarity {mode}
    // ? EXACT: 200 with the finished report. SEMANTIC: 202 with a PENDING report; poll the run.
    [HttpPost("api/paper-versions/{versionId:int:min(1)}/similarity")]
    [ProducesResponseType<SimilarityReportResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<SimilarityReportResponse>(StatusCodes.Status202Accepted)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Start(int versionId, [FromBody] StartSimilarityRequest request)
    {
        SimilarityReportResponse report = await _similarity.StartAsync(ActorContext.From(User), versionId, request.Mode);
        if (report.Status == "PENDING")
        {
            return Accepted($"/api/similarity-runs/{report.RunId}", report);
        }

        return Ok(report);
    }

    // * GET /api/paper-versions/{versionId}/similarity: earlier checks, with a stale flag
    [HttpGet("api/paper-versions/{versionId:int:min(1)}/similarity")]
    [ProducesResponseType<List<SimilarityRunSummary>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(int versionId)
    {
        return Ok(await _similarity.ListRunsAsync(ActorContext.From(User), versionId));
    }

    // * GET /api/similarity-runs/{runId}: the report (409 STALE_REPORT once the draft has changed)
    [HttpGet("api/similarity-runs/{runId:int:min(1)}")]
    [ProducesResponseType<SimilarityReportResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Get(int runId)
    {
        return Ok(await _similarity.GetReportAsync(ActorContext.From(User), runId));
    }
}
