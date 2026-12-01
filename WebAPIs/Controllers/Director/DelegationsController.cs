using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WebAPIs.Errors;
using WebAPIs.Models.Auth;
using WebAPIs.Models.Staff;
using WebAPIs.Services.Auth;
using WebAPIs.Services.Director;

namespace WebAPIs.Controllers.Director;

// * Acting Director delegations
[ApiController]
public class DelegationsController : ControllerBase
{
    private const string AnyActiveRole = RoleCodes.Teacher + "," + RoleCodes.Hod + "," + RoleCodes.Director + "," + RoleCodes.DataCell;

    private readonly DelegationService _delegationService;

    public DelegationsController(DelegationService delegationService)
    {
        _delegationService = delegationService;
    }

    // * GET /api/delegations: the Director sees all; anyone else sees delegations given to them
    [HttpGet("api/delegations")]
    [Authorize(Roles = AnyActiveRole)]
    [ProducesResponseType<List<DelegationResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetDelegations()
    {
        int actorId = CurrentUser.GetUserId(User);
        bool actorIsDirector = User.IsInRole(RoleCodes.Director);
        List<DelegationResponse> delegations = await _delegationService.GetDelegationsAsync(actorId, actorIsDirector);
        return Ok(delegations);
    }

    // * POST /api/director/delegations grants temporary Acting Director authority
    [HttpPost("api/director/delegations")]
    [Authorize(Roles = RoleCodes.Director)]
    [ProducesResponseType<DelegationResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Grant([FromBody] GrantDelegationRequest request)
    {
        int actorId = CurrentUser.GetUserId(User);
        DelegationResponse delegation = await _delegationService.GrantAsync(actorId, request);
        return Ok(delegation);
    }

    // * DELETE /api/director/delegations/{delegationId} revokes it immediately (history is kept)
    [HttpDelete("api/director/delegations/{delegationId:int:min(1)}")]
    [Authorize(Roles = RoleCodes.Director)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Revoke(int delegationId)
    {
        int actorId = CurrentUser.GetUserId(User);
        await _delegationService.RevokeAsync(actorId, delegationId);
        return NoContent();
    }
}
