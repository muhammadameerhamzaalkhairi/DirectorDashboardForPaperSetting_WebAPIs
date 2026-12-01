using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WebAPIs.Errors;
using WebAPIs.Models.Auth;
using WebAPIs.Models.Coverage;
using WebAPIs.Services.Auth;
using WebAPIs.Services.Coverage;

namespace WebAPIs.Controllers.Teacher;

// * Teachers record topic coverage per section; the setter starts drafting once coverage allows it
// ! Active role must be TEACHER
[ApiController]
[Authorize(Roles = RoleCodes.Teacher)]
public class TeacherCoverageController : ControllerBase
{
    private readonly CoverageService _coverageService;

    public TeacherCoverageController(CoverageService coverageService)
    {
        _coverageService = coverageService;
    }

    // * GET /api/teacher/course-exams/{examId}/coverage: the outline and the teacher's own sections
    [HttpGet("api/teacher/course-exams/{examId:int:min(1)}/coverage")]
    [ProducesResponseType<TeacherCoverageResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetMyCoverage(int examId)
    {
        return Ok(await _coverageService.GetTeacherCoverageAsync(ActorContext.From(User), examId));
    }

    // * PUT /api/teacher/course-exams/{examId}/coverage/{teachingAssignmentId}: save or submit one section
    [HttpPut("api/teacher/course-exams/{examId:int:min(1)}/coverage/{teachingAssignmentId:int:min(1)}")]
    [ProducesResponseType<TeacherCoverageResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> SaveCoverage(int examId, int teachingAssignmentId, [FromBody] SaveCoverageRequest request)
    {
        return Ok(await _coverageService.SaveCoverageAsync(ActorContext.From(User), examId, teachingAssignmentId, request));
    }

    // * POST /api/teacher/papers/{paperId}/drafts: start drafting (refused with reasons while blocked)
    [HttpPost("api/teacher/papers/{paperId:int:min(1)}/drafts")]
    [ProducesResponseType<DraftStartedResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> StartDrafting(int paperId, [FromBody] StartDraftingRequest? request)
    {
        return Ok(await _coverageService.StartDraftingAsync(ActorContext.From(User), paperId, request ?? new StartDraftingRequest()));
    }
}
