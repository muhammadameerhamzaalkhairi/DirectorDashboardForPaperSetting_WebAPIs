using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WebAPIs.Errors;
using WebAPIs.Models.Auth;
using WebAPIs.Models.Planning;
using WebAPIs.Services.Auth;
using WebAPIs.Services.Planning;

namespace WebAPIs.Controllers.DataCell;

// * Data Cell adds an exam cycle so HODs can plan the Final before its datesheet
// ? Adding a cycle does not change the current exam; only Confirm & Set Current does
[ApiController]
[Route("api/datacell/exam-cycles")]
[Authorize(Roles = RoleCodes.DataCell)]
public class ExamCyclesController : ControllerBase
{
    private readonly PlanningService _planningService;

    public ExamCyclesController(PlanningService planningService)
    {
        _planningService = planningService;
    }

    // * POST /api/datacell/exam-cycles
    [HttpPost]
    [ProducesResponseType<ExamCycleResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Add([FromBody] AddExamCycleRequest request)
    {
        return Ok(await _planningService.AddExamCycleAsync(ActorContext.From(User), request));
    }
}
