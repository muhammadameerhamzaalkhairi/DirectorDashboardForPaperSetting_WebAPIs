using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WebAPIs.Errors;
using WebAPIs.Models.Auth;
using WebAPIs.Models.Planning;
using WebAPIs.Services.Auth;
using WebAPIs.Services.Planning;

namespace WebAPIs.Controllers.Teacher;

// * Teachers define their course's CLOs and propose separate sets for Mid and Final
// ! Active role must be TEACHER, and the teacher must teach the course
[ApiController]
[Authorize(Roles = RoleCodes.Teacher)]
public class TeacherPlanningController : ControllerBase
{
    private readonly PlanningService _planningService;

    public TeacherPlanningController(PlanningService planningService)
    {
        _planningService = planningService;
    }

    // * GET /api/teacher/course-exams/{examId}/clos
    [HttpGet("api/teacher/course-exams/{examId:int:min(1)}/clos")]
    [ProducesResponseType<TeacherExamClosResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetClos(int examId)
    {
        return Ok(await _planningService.GetTeacherClosAsync(ActorContext.From(User), examId));
    }

    // * PUT /api/teacher/course-exams/{examId}/clo-proposal replaces this teacher's proposal
    [HttpPut("api/teacher/course-exams/{examId:int:min(1)}/clo-proposal")]
    [ProducesResponseType<TeacherExamClosResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Propose(int examId, [FromBody] CloSelectionRequest request)
    {
        return Ok(await _planningService.ProposeClosAsync(ActorContext.From(User), examId, request));
    }

    // * POST /api/teacher/course-exams/{examId}/clos adds a CLO to the course outline
    [HttpPost("api/teacher/course-exams/{examId:int:min(1)}/clos")]
    [ProducesResponseType<TeacherExamClosResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> AddClo(int examId, [FromBody] CloRequest request)
    {
        return Ok(await _planningService.AddCloAsync(ActorContext.From(User), examId, request));
    }

    // * PUT /api/teacher/clos/{cloId} rewords a CLO that no HOD has confirmed yet
    [HttpPut("api/teacher/clos/{cloId:int:min(1)}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UpdateClo(int cloId, [FromBody] CloRequest request)
    {
        await _planningService.UpdateCloAsync(ActorContext.From(User), cloId, request);
        return NoContent();
    }
}
