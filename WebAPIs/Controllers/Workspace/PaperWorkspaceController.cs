using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WebAPIs.Errors;
using WebAPIs.Models.Auth;
using WebAPIs.Models.Workspace;
using WebAPIs.Services.Auth;
using WebAPIs.Services.Workspace;

namespace WebAPIs.Controllers.Workspace;

// * Paper workspace: read the draft, edit questions, order, Trash/Restore and images
// ? Reads: the paper's teachers, the department's HOD, the Director, an Acting Director.
// ? Changes: the setter, or another course teacher for their own EXTRA questions.
// ! Every change sends expectedRowVersion; a stale token returns 409 VERSION_CONFLICT.
[ApiController]
[Authorize(Roles = RoleCodes.Teacher + "," + RoleCodes.Hod + "," + RoleCodes.Director)]
public class PaperWorkspaceController : ControllerBase
{
    private readonly PaperWorkspaceService _workspace;

    public PaperWorkspaceController(PaperWorkspaceService workspace)
    {
        _workspace = workspace;
    }

    // * GET /api/papers/{paperId}/versions
    [HttpGet("api/papers/{paperId:int:min(1)}/versions")]
    [ProducesResponseType<List<PaperVersionListItem>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetVersions(int paperId)
    {
        return Ok(await _workspace.GetVersionsAsync(ActorContext.From(User), paperId));
    }

    // * GET /api/paper-versions/{versionId}/workspace
    [HttpGet("api/paper-versions/{versionId:int:min(1)}/workspace")]
    [ProducesResponseType<PaperWorkspaceResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetWorkspace(int versionId)
    {
        return Ok(await _workspace.GetWorkspaceAsync(ActorContext.From(User), versionId));
    }

    // * GET /api/paper-versions/{versionId}/trash
    [HttpGet("api/paper-versions/{versionId:int:min(1)}/trash")]
    [ProducesResponseType<List<TrashItemResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetTrash(int versionId)
    {
        return Ok(await _workspace.GetTrashAsync(ActorContext.From(User), versionId));
    }

    // * GET /api/question-versions/{questionVersionId}/history
    [HttpGet("api/question-versions/{questionVersionId:int:min(1)}/history")]
    [ProducesResponseType<List<QuestionRevisionResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetQuestionHistory(int questionVersionId)
    {
        return Ok(await _workspace.GetQuestionHistoryAsync(ActorContext.From(User), questionVersionId));
    }

    // * PUT /api/paper-versions/{versionId}/instructions (setter)
    [HttpPut("api/paper-versions/{versionId:int:min(1)}/instructions")]
    [ProducesResponseType<DraftChangeResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> SaveInstructions(int versionId, [FromBody] SaveInstructionsRequest request)
    {
        return Ok(await _workspace.SaveInstructionsAsync(ActorContext.From(User), versionId, request));
    }

    // * POST /api/paper-versions/{versionId}/questions adds a question (MAIN: setter; EXTRA: any course teacher)
    [HttpPost("api/paper-versions/{versionId:int:min(1)}/questions")]
    [ProducesResponseType<DraftChangeResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> AddQuestion(int versionId, [FromBody] SaveQuestionRequest request)
    {
        return Ok(await _workspace.SaveQuestionAsync(ActorContext.From(User), versionId, null, request));
    }

    // * PUT /api/paper-versions/{versionId}/questions/{paperItemId} saves a new revision of the question
    [HttpPut("api/paper-versions/{versionId:int:min(1)}/questions/{paperItemId:int:min(1)}")]
    [ProducesResponseType<DraftChangeResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UpdateQuestion(int versionId, int paperItemId, [FromBody] SaveQuestionRequest request)
    {
        return Ok(await _workspace.SaveQuestionAsync(ActorContext.From(User), versionId, paperItemId, request));
    }

    // * POST /api/paper-versions/{versionId}/question-assignments gives the next Full Paper position to a teacher (setter)
    [HttpPost("api/paper-versions/{versionId:int:min(1)}/question-assignments")]
    [ProducesResponseType<DraftChangeResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> AssignQuestion(int versionId, [FromBody] AssignQuestionRequest request)
    {
        return Ok(await _workspace.AssignQuestionAsync(ActorContext.From(User), versionId, null, request));
    }

    // * PUT /api/paper-versions/{versionId}/question-assignments/{assignmentId} changes the teacher (setter)
    [HttpPut("api/paper-versions/{versionId:int:min(1)}/question-assignments/{assignmentId:int:min(1)}")]
    [ProducesResponseType<DraftChangeResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ChangeAssignment(int versionId, int assignmentId, [FromBody] AssignQuestionRequest request)
    {
        return Ok(await _workspace.AssignQuestionAsync(ActorContext.From(User), versionId, assignmentId, request));
    }

    // * DELETE /api/paper-versions/{versionId}/question-assignments/{assignmentId}?expectedRowVersion= (setter)
    [HttpDelete("api/paper-versions/{versionId:int:min(1)}/question-assignments/{assignmentId:int:min(1)}")]
    [ProducesResponseType<DraftChangeResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> CancelAssignment(int versionId, int assignmentId, [FromQuery] string expectedRowVersion)
    {
        return Ok(await _workspace.CancelAssignmentAsync(ActorContext.From(User), versionId, assignmentId, expectedRowVersion));
    }

    // * PUT /api/paper-versions/{versionId}/items/{paperItemId}/placement moves between MAIN and EXTRA (setter)
    [HttpPut("api/paper-versions/{versionId:int:min(1)}/items/{paperItemId:int:min(1)}/placement")]
    [ProducesResponseType<DraftChangeResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> MoveItem(int versionId, int paperItemId, [FromBody] MoveItemRequest request)
    {
        return Ok(await _workspace.MoveItemAsync(ActorContext.From(User), versionId, paperItemId, request));
    }

    // * PUT /api/paper-versions/{versionId}/order sets the order of one tab (setter)
    [HttpPut("api/paper-versions/{versionId:int:min(1)}/order")]
    [ProducesResponseType<DraftChangeResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Reorder(int versionId, [FromBody] ReorderItemsRequest request)
    {
        return Ok(await _workspace.ReorderItemsAsync(ActorContext.From(User), versionId, request));
    }

    // * POST /api/paper-versions/{versionId}/items/{paperItemId}/trash (setter)
    [HttpPost("api/paper-versions/{versionId:int:min(1)}/items/{paperItemId:int:min(1)}/trash")]
    [ProducesResponseType<DraftChangeResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Trash(int versionId, int paperItemId, [FromBody] TrashItemRequest request)
    {
        return Ok(await _workspace.SetTrashAsync(ActorContext.From(User), versionId, paperItemId, false, request.ExpectedRowVersion));
    }

    // * POST /api/paper-versions/{versionId}/items/{paperItemId}/restore returns it to MAIN or EXTRA (setter)
    [HttpPost("api/paper-versions/{versionId:int:min(1)}/items/{paperItemId:int:min(1)}/restore")]
    [ProducesResponseType<DraftChangeResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Restore(int versionId, int paperItemId, [FromBody] TrashItemRequest request)
    {
        return Ok(await _workspace.SetTrashAsync(ActorContext.From(User), versionId, paperItemId, true, request.ExpectedRowVersion));
    }

    // * POST /api/paper-versions/{versionId}/items/{paperItemId}/attachments
    // ? multipart/form-data: file, expectedRowVersion, optional partKey and displayOrder (default: last)
    [HttpPost("api/paper-versions/{versionId:int:min(1)}/items/{paperItemId:int:min(1)}/attachments")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(PaperWorkspaceService.MaxImageBytes + 64 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = PaperWorkspaceService.MaxImageBytes + 64 * 1024)]
    [ProducesResponseType<DraftChangeResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> AddAttachment(int versionId, int paperItemId, IFormFile? file, [FromForm] string expectedRowVersion, [FromForm] int? partKey, [FromForm] int? displayOrder)
    {
        return Ok(await _workspace.AddAttachmentAsync(ActorContext.From(User), versionId, paperItemId, file, expectedRowVersion, partKey, displayOrder));
    }

    // * PUT /api/paper-versions/{versionId}/items/{paperItemId}/attachments/order
    [HttpPut("api/paper-versions/{versionId:int:min(1)}/items/{paperItemId:int:min(1)}/attachments/order")]
    [ProducesResponseType<DraftChangeResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ReorderAttachments(int versionId, int paperItemId, [FromBody] ReorderAttachmentsRequest request)
    {
        return Ok(await _workspace.ReorderAttachmentsAsync(ActorContext.From(User), versionId, paperItemId, request));
    }

    // * DELETE /api/paper-versions/{versionId}/attachments/{attachmentId}?expectedRowVersion=
    [HttpDelete("api/paper-versions/{versionId:int:min(1)}/attachments/{attachmentId:int:min(1)}")]
    [ProducesResponseType<DraftChangeResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> RemoveAttachment(int versionId, int attachmentId, [FromQuery] string expectedRowVersion)
    {
        return Ok(await _workspace.RemoveAttachmentAsync(ActorContext.From(User), versionId, attachmentId, expectedRowVersion));
    }

    // * GET /api/paper-versions/{versionId}/attachments/{attachmentId}/file streams an image to authorized staff
    // ! The path comes from FILE_ASSET, never from the request
    [HttpGet("api/paper-versions/{versionId:int:min(1)}/attachments/{attachmentId:int:min(1)}/file")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetAttachmentFile(int versionId, int attachmentId)
    {
        StoredFile file = await _workspace.GetAttachmentFileAsync(ActorContext.From(User), versionId, attachmentId);
        Response.Headers.CacheControl = "private, no-store";
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return PhysicalFile(file.FullPath, file.MimeType);
    }
}
