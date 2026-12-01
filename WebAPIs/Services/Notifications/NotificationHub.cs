using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace WebAPIs.Services.Notifications;

// * SignalR hub for live notifications: /hubs/notifications
// ? Clients connect with their session id as the access token (SignalR's accessTokenFactory).
// ? The server sends one event, "notificationReceived", with a NotificationResponse.
// ? Each connection is mapped to its user id, so a notification reaches only its recipient.
[Authorize]
public class NotificationHub : Hub
{
    public const string Path = "/hubs/notifications";
    public const string ReceivedEvent = "notificationReceived";

    private readonly ILogger<NotificationHub> _logger;

    public NotificationHub(ILogger<NotificationHub> logger)
    {
        _logger = logger;
    }

    public override Task OnConnectedAsync()
    {
        _logger.LogInformation("User {UserId} connected to live notifications", Context.UserIdentifier);
        return base.OnConnectedAsync();
    }
}
