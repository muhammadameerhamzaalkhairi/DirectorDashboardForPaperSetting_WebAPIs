using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WebAPIs.Errors;
using WebAPIs.Models.AcademicImport;
using WebAPIs.Models.Auth;
using WebAPIs.Services.AcademicImport;
using WebAPIs.Services.Auth;

namespace WebAPIs.Controllers.DataCell;

// * Data Cell uploads the academic workbook and reviews an editable preview
// ! Only a session whose active role is DATA_CELL may call these endpoints
[ApiController]
[Route("api/datacell/academic-imports/previews")]
[Authorize(Roles = RoleCodes.DataCell)]
public class AcademicImportsController : ControllerBase
{
    private readonly AcademicImportService _importService;

    public AcademicImportsController(AcademicImportService importService)
    {
        _importService = importService;
    }

    // * POST /api/datacell/academic-imports/previews (multipart/form-data, field "file")
    [HttpPost]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(AcademicImportService.MaxFileBytes + 64 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = AcademicImportService.MaxFileBytes + 64 * 1024)]
    [ProducesResponseType<AcademicWorkbookPreviewResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Upload(IFormFile? file)
    {
        int userId = CurrentUser.GetUserId(User);
        AcademicWorkbookPreviewResponse preview = await _importService.UploadAsync(userId, file);
        return Ok(preview);
    }

    // * GET /api/datacell/academic-imports/previews/{previewId}
    [HttpGet("{previewId:guid}")]
    [ProducesResponseType<AcademicWorkbookPreviewResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(Guid previewId)
    {
        int userId = CurrentUser.GetUserId(User);
        AcademicWorkbookPreviewResponse preview = await _importService.GetAsync(previewId, userId);
        return Ok(preview);
    }

    // * PUT /api/datacell/academic-imports/previews/{previewId}/sheets/{sheet}/rows/{rowNumber}
    [HttpPut("{previewId:guid}/sheets/{sheet}/rows/{rowNumber:int:min(2)}")]
    [ProducesResponseType<AcademicWorkbookPreviewResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateRow(Guid previewId, string sheet, int rowNumber, [FromBody] UpdatePreviewRowRequest request)
    {
        int userId = CurrentUser.GetUserId(User);
        AcademicWorkbookPreviewResponse preview = await _importService.UpdateRowAsync(previewId, userId, sheet, rowNumber, request);
        return Ok(preview);
    }

    // * DELETE /api/datacell/academic-imports/previews/{previewId}/sheets/{sheet}/rows/{rowNumber}
    [HttpDelete("{previewId:guid}/sheets/{sheet}/rows/{rowNumber:int:min(2)}")]
    [ProducesResponseType<AcademicWorkbookPreviewResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteRow(Guid previewId, string sheet, int rowNumber)
    {
        int userId = CurrentUser.GetUserId(User);
        AcademicWorkbookPreviewResponse preview = await _importService.DeleteRowAsync(previewId, userId, sheet, rowNumber);
        return Ok(preview);
    }

    // * POST /api/datacell/academic-imports/previews/{previewId}/publish
    // ? Safe to retry: publishing the same preview again returns the first result (alreadyPublished = true)
    [HttpPost("{previewId:guid}/publish")]
    [ProducesResponseType<PublishResultResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Publish(Guid previewId)
    {
        int userId = CurrentUser.GetUserId(User);
        PublishResultResponse result = await _importService.PublishAsync(previewId, userId);
        return Ok(result);
    }

    // * DELETE /api/datacell/academic-imports/previews/{previewId} discards the preview
    [HttpDelete("{previewId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    public IActionResult Discard(Guid previewId)
    {
        int userId = CurrentUser.GetUserId(User);
        _importService.Discard(previewId, userId);
        return NoContent();
    }
}
