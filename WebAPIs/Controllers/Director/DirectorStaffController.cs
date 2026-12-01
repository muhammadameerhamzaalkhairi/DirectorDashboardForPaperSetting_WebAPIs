using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WebAPIs.Errors;
using WebAPIs.Models.Auth;
using WebAPIs.Models.Staff;
using WebAPIs.Services.Auth;
using WebAPIs.Services.Director;

namespace WebAPIs.Controllers.Director;

// * Director's per-staff actions: eligible roles and account activation
[ApiController]
[Route("api/director/staff/{userId:int:min(1)}")]
[Authorize(Roles = RoleCodes.Director)]
public class DirectorStaffController : ControllerBase
{
    private readonly RoleGrantService _roleGrantService;

    public DirectorStaffController(RoleGrantService roleGrantService)
    {
        _roleGrantService = roleGrantService;
    }

    // * GET /api/director/staff/{userId}/role-options lists the roles this person can be granted
    [HttpGet("role-options")]
    [ProducesResponseType<RoleOptionsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetRoleOptions(int userId)
    {
        RoleOptionsResponse options = await _roleGrantService.GetRoleOptionsAsync(userId);
        return Ok(options);
    }

    // * PUT /api/director/staff/{userId}/active activates or deactivates the account
    [HttpPut("active")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> SetActive(int userId, [FromBody] SetStaffActiveRequest request)
    {
        int actorId = CurrentUser.GetUserId(User);
        await _roleGrantService.SetStaffActiveAsync(actorId, userId, request.IsActive!.Value);
        return NoContent();
    }
}
