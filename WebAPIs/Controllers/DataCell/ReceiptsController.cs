using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WebAPIs.Errors;
using WebAPIs.Models.Auth;
using WebAPIs.Models.Printing;
using WebAPIs.Services.Auth;
using WebAPIs.Services.Printing;

namespace WebAPIs.Controllers.DataCell;

// * Data Cell records receipt of sealed printed papers
[ApiController]
[Route("api/datacell/receipts")]
[Authorize(Roles = RoleCodes.DataCell)]
public class ReceiptsController : ControllerBase
{
    private readonly ReceiptService _receipts;

    public ReceiptsController(ReceiptService receipts)
    {
        _receipts = receipts;
    }

    // * GET /api/datacell/receipts/pending: approved papers awaiting the sealed packet
    [HttpGet("pending")]
    [ProducesResponseType<List<PendingReceiptItem>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetPending()
    {
        return Ok(await _receipts.GetPendingAsync());
    }

    // * POST /api/datacell/receipts: record the sealed packet once
    [HttpPost]
    [ProducesResponseType<ReceiptResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Record([FromBody] RecordReceiptRequest request)
    {
        return Ok(await _receipts.RecordAsync(ActorContext.From(User), request));
    }

    // * GET /api/datacell/receipts: papers already received
    [HttpGet]
    [ProducesResponseType<List<HandoverStatusResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetReceived()
    {
        return Ok(await _receipts.GetReceivedAsync(ActorContext.From(User)));
    }
}
