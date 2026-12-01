using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WebAPIs.Errors;
using WebAPIs.Models.Auth;
using WebAPIs.Models.Notifications;
using WebAPIs.Services.Auth;
using WebAPIs.Services.Notifications;

namespace WebAPIs.Controllers.Notifications;

// * Each user's notifications (live delivery: SignalR hub /hubs/notifications, event "notificationReceived")
[ApiController]
[Authorize(Roles = RoleCodes.Teacher + "," + RoleCodes.Hod + "," + RoleCodes.Director + "," + RoleCodes.DataCell)]
public class NotificationsController : ControllerBase
{
    private readonly NotificationService _notifications;

    public NotificationsController(NotificationService notifications)
    {
        _notifications = notifications;
    }

    // * GET /api/notifications?unreadOnly=
    [HttpGet("api/notifications")]
    [ProducesResponseType<NotificationListResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] bool unreadOnly = false)
    {
        return Ok(await _notifications.ListAsync(ActorContext.From(User), unreadOnly));
    }

    // * POST /api/notifications/{notificationId}/read
    [HttpPost("api/notifications/{notificationId:int:min(1)}/read")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> MarkRead(int notificationId)
    {
        await _notifications.MarkReadAsync(ActorContext.From(User), notificationId);
        return NoContent();
    }

    // * POST /api/notifications/read-all
    [HttpPost("api/notifications/read-all")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> MarkAllRead()
    {
        int updated = await _notifications.MarkAllReadAsync(ActorContext.From(User));
        return Ok(new { markedRead = updated });
    }

    // * POST /api/papers/{paperId}/reminders: Director (or Acting Director) reminds the setter
    [HttpPost("api/papers/{paperId:int:min(1)}/reminders")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> RemindSetter(int paperId)
    {
        await _notifications.RemindSetterAsync(ActorContext.From(User), paperId);
        return NoContent();
    }
}
