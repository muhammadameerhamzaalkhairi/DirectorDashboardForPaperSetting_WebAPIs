using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WebAPIs.Errors;
using WebAPIs.Models.Archive;
using WebAPIs.Models.Auth;
using WebAPIs.Models.Workspace;
using WebAPIs.Services.Archive;
using WebAPIs.Services.Auth;

namespace WebAPIs.Controllers.Workspace;

// * Reuse of approved past papers of the same course
// ? Listing, preview and check: anyone who can read the draft. Paste: the setter only.
[ApiController]
[Route("api/paper-versions/{versionId:int:min(1)}/archive")]
[Authorize(Roles = RoleCodes.Teacher + "," + RoleCodes.Hod + "," + RoleCodes.Director)]
public class ArchiveController : ControllerBase
{
    private readonly ArchiveService _archive;

    public ArchiveController(ArchiveService archive)
    {
        _archive = archive;
    }

    // * GET /api/paper-versions/{versionId}/archive
    [HttpGet]
    [ProducesResponseType<List<ArchiveSourceResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSources(int versionId)
    {
        return Ok(await _archive.GetSourcesAsync(ActorContext.From(User), versionId));
    }

    // * GET /api/paper-versions/{versionId}/archive/{sourceVersionId}/preview: editable copy with scope issues
    [HttpGet("{sourceVersionId:int:min(1)}/preview")]
    [ProducesResponseType<PastePreviewResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetPreview(int versionId, int sourceVersionId)
    {
        return Ok(await _archive.GetPreviewAsync(ActorContext.From(User), versionId, sourceVersionId));
    }

    // * POST .../paste/check: problems and marks impact of the edited selection (nothing is saved)
    [HttpPost("{sourceVersionId:int:min(1)}/paste/check")]
    [ProducesResponseType<PasteCheckResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Check(int versionId, int sourceVersionId, [FromBody] PasteCheckRequest request)
    {
        return Ok(await _archive.CheckAsync(ActorContext.From(User), versionId, sourceVersionId, request));
    }

    // * POST .../paste: add the edited questions to the draft as MAIN questions (setter)
    [HttpPost("{sourceVersionId:int:min(1)}/paste")]
    [ProducesResponseType<DraftChangeResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Paste(int versionId, int sourceVersionId, [FromBody] PasteRequest request)
    {
        return Ok(await _archive.PasteAsync(ActorContext.From(User), versionId, sourceVersionId, request));
    }
}
