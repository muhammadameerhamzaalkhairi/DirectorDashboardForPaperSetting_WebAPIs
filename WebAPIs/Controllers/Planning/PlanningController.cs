using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WebAPIs.Errors;
using WebAPIs.Models.Auth;
using WebAPIs.Models.Planning;
using WebAPIs.Services.Auth;
using WebAPIs.Services.Planning;

namespace WebAPIs.Controllers.Planning;

// * Course exams (Mid and Final) for the active role's planning list
[ApiController]
[Route("api/planning/course-exams")]
[Authorize(Roles = RoleCodes.Teacher + "," + RoleCodes.Hod + "," + RoleCodes.Director + "," + RoleCodes.DataCell)]
public class PlanningController : ControllerBase
{
    private readonly PlanningService _planningService;

    public PlanningController(PlanningService planningService)
    {
        _planningService = planningService;
    }

    // * GET /api/planning/course-exams?sessionId= (default: the current exam's session)
    // ? Teacher: courses they teach. HOD: their department's courses. Director and Data Cell: all.
    [HttpGet]
    [ProducesResponseType<List<CourseExamSummaryResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] int? sessionId)
    {
        ActorContext actor = ActorContext.From(User);
        return Ok(await _planningService.ListExamsAsync(actor, sessionId));
    }
}
