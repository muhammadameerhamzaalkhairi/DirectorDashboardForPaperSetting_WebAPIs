using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WebAPIs.Errors;
using WebAPIs.Models.Auth;
using WebAPIs.Models.Director;
using WebAPIs.Models.Staff;
using WebAPIs.Services.Auth;
using WebAPIs.Services.Director;

namespace WebAPIs.Controllers.Director;

// * Director manages privileged role grants
// ! Only a session whose active role is DIRECTOR may call these endpoints
[ApiController]
[Route("api/director/role-grants")]
[Authorize(Roles = RoleCodes.Director)]
public class RoleGrantsController : ControllerBase
{
    private readonly RoleGrantService _roleGrantService;

    public RoleGrantsController(RoleGrantService roleGrantService)
    {
        _roleGrantService = roleGrantService;
    }

    // * GET /api/director/role-grants lists every active role grant
    [HttpGet]
    [ProducesResponseType<List<RoleGrantResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetActiveRoleGrants()
    {
        List<RoleGrantResponse> grants = await _roleGrantService.GetActiveRoleGrantsAsync();
        return Ok(grants);
    }

    // * POST /api/director/role-grants grants a role after eligibility checks
    [HttpPost]
    [ProducesResponseType<StaffRoleResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Grant([FromBody] GrantRoleRequest request)
    {
        int actorId = CurrentUser.GetUserId(User);
        StaffRoleResponse grant = await _roleGrantService.GrantRoleAsync(actorId, request);
        return Ok(grant);
    }

    // * DELETE /api/director/role-grants/{userRoleId} ends a role (history is kept)
    [HttpDelete("{userRoleId:int:min(1)}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> End(int userRoleId)
    {
        int actorId = CurrentUser.GetUserId(User);
        await _roleGrantService.EndRoleAsync(actorId, userRoleId);
        return NoContent();
    }
}
