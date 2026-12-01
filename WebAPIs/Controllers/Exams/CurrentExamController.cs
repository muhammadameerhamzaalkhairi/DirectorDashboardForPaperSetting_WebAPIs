using Microsoft.AspNetCore.Mvc;
using WebAPIs.Errors;
using WebAPIs.Models.Datesheets;
using WebAPIs.Services.Auth;
using WebAPIs.Services.Exams;

namespace WebAPIs.Controllers.Exams;

// * The current exam that every role's dashboard defaults to
[ApiController]
[Route("api/exams/current")]
public class CurrentExamController : ControllerBase
{
    private readonly CurrentExamService _currentExamService;

    public CurrentExamController(CurrentExamService currentExamService)
    {
        _currentExamService = currentExamService;
    }

    // * GET /api/exams/current (any signed-in user with an active role)
    [HttpGet]
    [ProducesResponseType<CurrentExamResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Get()
    {
        // ! Same rule as dbo.usp_GetCurrentExam: an active role is required
        if (CurrentUser.GetActiveUserRoleId(User) == null)
        {
            throw new ApiException(StatusCodes.Status403Forbidden, ErrorCodes.NoActiveRole, "Your session has no active role. Switch to an active role first.");
        }

        CurrentExamResponse current = await _currentExamService.GetCurrentExamAsync();
        return Ok(current);
    }
}
