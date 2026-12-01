using Microsoft.AspNetCore.Mvc;
using WebAPIs.Errors;
using WebAPIs.Models.Profiles;
using WebAPIs.Services.Auth;
using WebAPIs.Services.Profiles;

namespace WebAPIs.Controllers.Profiles;

// * The signed-in user's own profile; every action applies to the caller only
[ApiController]
[Route("api/profile")]
public class ProfileController : ControllerBase
{
    private readonly ProfileService _profileService;

    public ProfileController(ProfileService profileService)
    {
        _profileService = profileService;
    }

    // * GET /api/profile
    [HttpGet]
    [ProducesResponseType<ProfileResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get()
    {
        int userId = CurrentUser.GetUserId(User);
        return Ok(await _profileService.GetAsync(userId));
    }

    // * PUT /api/profile changes name and phone
    [HttpPut]
    [ProducesResponseType<ProfileResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Update([FromBody] UpdateProfileRequest request)
    {
        int userId = CurrentUser.GetUserId(User);
        return Ok(await _profileService.UpdateAsync(userId, request));
    }

    // * POST /api/profile/photo (multipart/form-data, field "file"; PNG, JPEG or WebP up to 2 MB)
    [HttpPost("photo")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(ProfileService.MaxPhotoBytes + 64 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = ProfileService.MaxPhotoBytes + 64 * 1024)]
    [ProducesResponseType<ProfileResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> UploadPhoto(IFormFile? file)
    {
        int userId = CurrentUser.GetUserId(User);
        return Ok(await _profileService.UploadPhotoAsync(userId, file));
    }

    // * DELETE /api/profile/photo removes the photo from the profile
    [HttpDelete("photo")]
    [ProducesResponseType<ProfileResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> RemovePhoto()
    {
        int userId = CurrentUser.GetUserId(User);
        return Ok(await _profileService.RemovePhotoAsync(userId));
    }
}
