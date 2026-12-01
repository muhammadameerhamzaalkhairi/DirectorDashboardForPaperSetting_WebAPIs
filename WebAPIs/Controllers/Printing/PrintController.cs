using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WebAPIs.Errors;
using WebAPIs.Models.Auth;
using WebAPIs.Models.Printing;
using WebAPIs.Services.Auth;
using WebAPIs.Services.Printing;

namespace WebAPIs.Controllers.Printing;

// * Approved-paper PDF and handover status
[ApiController]
[Authorize(Roles = RoleCodes.Teacher + "," + RoleCodes.Hod + "," + RoleCodes.Director + "," + RoleCodes.DataCell)]
public class PrintController : ControllerBase
{
    private readonly PrintService _print;

    public PrintController(PrintService print)
    {
        _print = print;
    }

    // * POST /api/papers/{paperId}/approved-pdf: generate from the exact approved revision
    [HttpPost("api/papers/{paperId:int:min(1)}/approved-pdf")]
    [ProducesResponseType<PrintExportResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Generate(int paperId)
    {
        return Ok(await _print.GenerateAsync(ActorContext.From(User), paperId));
    }

    // * GET /api/papers/{paperId}/approved-pdf: earlier exports
    [HttpGet("api/papers/{paperId:int:min(1)}/approved-pdf")]
    [ProducesResponseType<List<PrintExportResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ListExports(int paperId)
    {
        return Ok(await _print.ListExportsAsync(ActorContext.From(User), paperId));
    }

    // * GET /api/print-exports/{exportId}/file: download (checksum verified)
    [HttpGet("api/print-exports/{exportId:int:min(1)}/file")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Download(int exportId)
    {
        StoredPdf pdf = await _print.GetExportFileAsync(ActorContext.From(User), exportId);
        Response.Headers.CacheControl = "private, no-store";
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return PhysicalFile(pdf.FullPath, "application/pdf", pdf.FileName);
    }

    // * GET /api/papers/{paperId}/handover: approval, exports and sealed receipt (Received by Data Cell)
    [HttpGet("api/papers/{paperId:int:min(1)}/handover")]
    [ProducesResponseType<HandoverStatusResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetHandover(int paperId)
    {
        return Ok(await _print.GetHandoverAsync(ActorContext.From(User), paperId));
    }
}
