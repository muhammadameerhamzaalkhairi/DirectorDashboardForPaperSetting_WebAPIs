using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WebAPIs.Errors;
using WebAPIs.Models.Auth;
using WebAPIs.Models.Datesheets;
using WebAPIs.Services.Auth;
using WebAPIs.Services.Datesheets;

namespace WebAPIs.Controllers.DataCell;

// * Data Cell uploads the datesheet, checks the preview, then confirms it as the current exam
// ! Only a session whose active role is DATA_CELL may call these endpoints
[ApiController]
[Route("api/datacell/datesheets/previews")]
[Authorize(Roles = RoleCodes.DataCell)]
public class DatesheetsController : ControllerBase
{
    private readonly DatesheetService _datesheetService;

    public DatesheetsController(DatesheetService datesheetService)
    {
        _datesheetService = datesheetService;
    }

    // * POST /api/datacell/datesheets/previews (multipart/form-data, field "file")
    [HttpPost]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(DatesheetService.MaxFileBytes + 64 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = DatesheetService.MaxFileBytes + 64 * 1024)]
    [ProducesResponseType<DatesheetPreviewResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Upload(IFormFile? file)
    {
        int userId = CurrentUser.GetUserId(User);
        DatesheetPreviewResponse preview = await _datesheetService.UploadAsync(userId, file);
        return Ok(preview);
    }

    // * GET /api/datacell/datesheets/previews/{previewId}
    [HttpGet("{previewId:guid}")]
    [ProducesResponseType<DatesheetPreviewResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(Guid previewId)
    {
        int userId = CurrentUser.GetUserId(User);
        DatesheetPreviewResponse preview = await _datesheetService.GetAsync(previewId, userId);
        return Ok(preview);
    }

    // * POST /api/datacell/datesheets/previews/{previewId}/confirm (Confirm & Set Current)
    [HttpPost("{previewId:guid}/confirm")]
    [ProducesResponseType<DatesheetConfirmResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Confirm(Guid previewId)
    {
        int userId = CurrentUser.GetUserId(User);
        DatesheetConfirmResponse result = await _datesheetService.ConfirmAsync(previewId, userId);
        return Ok(result);
    }
}
