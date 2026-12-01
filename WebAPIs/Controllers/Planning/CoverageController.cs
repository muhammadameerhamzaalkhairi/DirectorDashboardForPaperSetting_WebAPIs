using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WebAPIs.Errors;
using WebAPIs.Models.Auth;
using WebAPIs.Models.Coverage;
using WebAPIs.Services.Auth;
using WebAPIs.Services.Coverage;

namespace WebAPIs.Controllers.Planning;

// * Coverage matrix, common topics and drafting readiness for one course exam
// ? Teachers of the course, the department's HOD, the Director and Data Cell may view it
[ApiController]
[Route("api/course-exams/{examId:int:min(1)}/coverage")]
[Authorize(Roles = RoleCodes.Teacher + "," + RoleCodes.Hod + "," + RoleCodes.Director + "," + RoleCodes.DataCell)]
public class CoverageController : ControllerBase
{
    private readonly CoverageService _coverageService;

    public CoverageController(CoverageService coverageService)
    {
        _coverageService = coverageService;
    }

    // * GET /api/course-exams/{examId}/coverage
    [HttpGet]
    [ProducesResponseType<CoverageMatrixResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetMatrix(int examId)
    {
        return Ok(await _coverageService.GetMatrixAsync(ActorContext.From(User), examId));
    }
}
