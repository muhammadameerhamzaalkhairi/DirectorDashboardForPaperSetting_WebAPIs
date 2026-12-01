using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WebAPIs.Errors;
using WebAPIs.Models.Auth;
using WebAPIs.Models.Planning;
using WebAPIs.Services.Auth;
using WebAPIs.Services.Planning;

namespace WebAPIs.Controllers.Hod;

// * HOD assigns setters and confirms or adjusts CLOs for Mid and Final
// ! Active role must be HOD, and the course must belong to that HOD role's department
[ApiController]
[Authorize(Roles = RoleCodes.Hod)]
public class HodPlanningController : ControllerBase
{
    private readonly PlanningService _planningService;

    public HodPlanningController(PlanningService planningService)
    {
        _planningService = planningService;
    }

    // * GET /api/hod/course-exams/{examId}/planning: setter choices and CLOs with proposals
    [HttpGet("api/hod/course-exams/{examId:int:min(1)}/planning")]
    [ProducesResponseType<ExamPlanningResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetPlanning(int examId)
    {
        return Ok(await _planningService.GetHodPlanningAsync(ActorContext.From(User), examId));
    }

    // * PUT /api/hod/course-exams/{examId}/setter assigns or changes the paper setter
    [HttpPut("api/hod/course-exams/{examId:int:min(1)}/setter")]
    [ProducesResponseType<ExamPlanningResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> AssignSetter(int examId, [FromBody] AssignSetterRequest request)
    {
        return Ok(await _planningService.AssignSetterAsync(ActorContext.From(User), examId, request.TeacherUserId));
    }

    // * PUT /api/hod/course-exams/{examId}/clos confirms or adjusts the exam's CLOs
    [HttpPut("api/hod/course-exams/{examId:int:min(1)}/clos")]
    [ProducesResponseType<ExamPlanningResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> ConfirmClos(int examId, [FromBody] CloSelectionRequest request)
    {
        return Ok(await _planningService.ConfirmClosAsync(ActorContext.From(User), examId, request));
    }

    // * POST /api/hod/offerings/{offeringId}/course-exams plans an exam the workbook did not configure
    [HttpPost("api/hod/offerings/{offeringId:int:min(1)}/course-exams")]
    [ProducesResponseType<CourseExamSummaryResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> ConfigureCourseExam(int offeringId, [FromBody] ConfigureCourseExamRequest request)
    {
        return Ok(await _planningService.ConfigureCourseExamAsync(ActorContext.From(User), offeringId, request));
    }
}
