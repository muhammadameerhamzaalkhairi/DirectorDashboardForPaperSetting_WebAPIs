using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WebAPIs.Errors;
using WebAPIs.Models.Auth;
using WebAPIs.Models.Staff;
using WebAPIs.Services.Profiles;
using WebAPIs.Services.Staff;

namespace WebAPIs.Controllers.Staff;

// * Staff directory and profile photos
[ApiController]
[Route("api/staff")]
public class StaffController : ControllerBase
{
    private const string AnyActiveRole = RoleCodes.Teacher + "," + RoleCodes.Hod + "," + RoleCodes.Director + "," + RoleCodes.DataCell;

    private readonly StaffDirectoryService _staffDirectory;
    private readonly ProfileService _profileService;

    public StaffController(StaffDirectoryService staffDirectory, ProfileService profileService)
    {
        _staffDirectory = staffDirectory;
        _profileService = profileService;
    }

    // * GET /api/staff?search=&includeInactive= (Director and Data Cell manage staff)
    [HttpGet]
    [Authorize(Roles = RoleCodes.Director + "," + RoleCodes.DataCell)]
    [ProducesResponseType<List<StaffSummaryResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetStaff([FromQuery] string? search, [FromQuery] bool includeInactive = false)
    {
        List<StaffSummaryResponse> staff = await _staffDirectory.GetStaffAsync(search, includeInactive);
        return Ok(staff);
    }

    // * GET /api/staff/{userId}/photo streams a profile photo to signed-in staff only
    // ! Never served from a public folder; the file path comes from FILE_ASSET, not from the request
    [HttpGet("{userId:int:min(1)}/photo")]
    [Authorize(Roles = AnyActiveRole)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetPhoto(int userId)
    {
        ProfilePhotoFile photo = await _profileService.GetPhotoAsync(userId);

        // ? Private cache: photos are for signed-in staff, not shared caches
        Response.Headers.CacheControl = "private, max-age=300";
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return PhysicalFile(photo.FullPath, photo.MimeType);
    }
}
