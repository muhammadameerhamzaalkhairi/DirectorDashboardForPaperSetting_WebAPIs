using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WebAPIs.Errors;
using WebAPIs.Models.Auth;
using WebAPIs.Models.Staff;
using WebAPIs.Services.Auth;
using WebAPIs.Services.Staff;

namespace WebAPIs.Controllers.DataCell;

// * Data Cell corrects imported staff details (name, email, designation, phone)
// ! Roles and passwords cannot be changed here
[ApiController]
[Route("api/datacell/staff")]
[Authorize(Roles = RoleCodes.DataCell)]
public class StaffDetailsController : ControllerBase
{
    private readonly StaffDirectoryService _staffDirectory;

    public StaffDetailsController(StaffDirectoryService staffDirectory)
    {
        _staffDirectory = staffDirectory;
    }

    // * PUT /api/datacell/staff/{userId}
    [HttpPut("{userId:int:min(1)}")]
    [ProducesResponseType<StaffSummaryResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UpdateDetails(int userId, [FromBody] UpdateStaffDetailsRequest request)
    {
        int actorId = CurrentUser.GetUserId(User);
        StaffSummaryResponse staff = await _staffDirectory.UpdateDetailsAsync(actorId, userId, request);
        return Ok(staff);
    }
}
