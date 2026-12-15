using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using WebAPIs.Data;
using WebAPIs.Models.Notifications;

namespace WebAPIs.Services.Notifications;

// * Wakes the dispatcher as soon as the API writes a notification (singleton)
public class NotificationSignal
{
    private readonly SemaphoreSlim _signal = new SemaphoreSlim(0, 1);

    public void Wake()
    {
        try
        {
            if (_signal.CurrentCount == 0)
            {
                _signal.Release();
            }
        }
        catch (SemaphoreFullException)
        {
            // ? Already signalled
        }
    }

    public async Task WaitAsync(TimeSpan timeout, CancellationToken cancellationToken)
    {
        try
        {
            await _signal.WaitAsync(timeout, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            // ? Shutting down
        }
    }
}

// * Pushes every new NOTIFICATION row to its recipient over SignalR
// ? Notifications are written by several procedures (assignment, reviews, deadline changes, reminders)
// ? and by the API (comments). Watching the table delivers all of them the same way.
// ? Rows that existed before this API process started are not replayed; clients read them over REST.
public class NotificationDispatcher : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IHubContext<NotificationHub> _hub;
    private readonly NotificationSignal _signal;
    private readonly ILogger<NotificationDispatcher> _logger;
    private readonly TimeSpan _pollInterval;

    public NotificationDispatcher(IServiceScopeFactory scopeFactory, IHubContext<NotificationHub> hub, NotificationSignal signal, IConfiguration configuration, ILogger<NotificationDispatcher> logger)
    {
        _scopeFactory = scopeFactory;
        _hub = hub;
        _signal = signal;
        _logger = logger;
        _pollInterval = TimeSpan.FromSeconds(Math.Max(1, configuration.GetValue<int>("Notifications:DispatchPollSeconds", 2)));
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        int lastDispatchedId = -1;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using IServiceScope scope = _scopeFactory.CreateScope();
                BiitDbContext db = scope.ServiceProvider.GetRequiredService<BiitDbContext>();

                // ? Start after the newest existing row
                if (lastDispatchedId < 0)
                {
                    // ORIGINAL LINQ (kept for reference)
                    // lastDispatchedId = await db.Notifications.AsNoTracking().MaxAsync(n => (int?)n.NotificationId, stoppingToken) ?? 0;
                    List<int?> newestIds = await db.Database
                        .SqlQuery<int?>($@"SELECT MAX(notification_id) AS Value FROM dbo.NOTIFICATION")
                        .ToListAsync(stoppingToken);
                    lastDispatchedId = newestIds[0] ?? 0;
                }

                // ORIGINAL LINQ (kept for reference)
                // var fresh = await db.Notifications.AsNoTracking()
                //     .Where(n => n.NotificationId > lastDispatchedId)
                //     .OrderBy(n => n.NotificationId)
                //     .Take(200)
                //     .Select(n => new { n.NotificationId, n.RecipientUserId, n.EventType, n.MessageText, n.PaperId, n.CreatedAt, n.ReadAt })
                //     .ToListAsync(stoppingToken);
                List<NewNotificationRow> fresh = await db.Database
                    .SqlQuery<NewNotificationRow>($@"
                        SELECT TOP (200)
                            notification_id AS NotificationId,
                            recipient_user_id AS RecipientUserId,
                            event_type AS EventType,
                            message_text AS MessageText,
                            paper_id AS PaperId,
                            created_at AS CreatedAt,
                            read_at AS ReadAt
                        FROM dbo.NOTIFICATION
                        WHERE notification_id > {lastDispatchedId}
                        ORDER BY notification_id")
                    .ToListAsync(stoppingToken);

                foreach (NewNotificationRow notification in fresh)
                {
                    NotificationResponse payload = new NotificationResponse
                    {
                        NotificationId = notification.NotificationId,
                        EventType = notification.EventType,
                        Message = notification.MessageText,
                        PaperId = notification.PaperId,
                        CreatedAtUtc = DateTime.SpecifyKind(notification.CreatedAt, DateTimeKind.Utc),
                        ReadAtUtc = notification.ReadAt == null ? null : DateTime.SpecifyKind(notification.ReadAt.Value, DateTimeKind.Utc),
                        Popup = notification.EventType == NotificationEvents.NewComment
                    };

                    // ! Only the recipient's connections receive it
                    await _hub.Clients.User(notification.RecipientUserId.ToString()).SendAsync(NotificationHub.ReceivedEvent, payload, stoppingToken);
                    lastDispatchedId = notification.NotificationId;
                }

                if (fresh.Count == 200)
                {
                    continue;
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "Notification dispatcher error; retrying");
            }

            await _signal.WaitAsync(_pollInterval, stoppingToken);
        }
    }

    // * One NOTIFICATION row to push
    private class NewNotificationRow
    {
        public int NotificationId { get; set; }

        public int RecipientUserId { get; set; }

        public string EventType { get; set; } = null!;

        public string MessageText { get; set; } = null!;

        public int? PaperId { get; set; }

        public DateTime CreatedAt { get; set; }

        public DateTime? ReadAt { get; set; }
    }
}

// * Runs dbo.usp_SendDueReminders on a timer: one in-app reminder per assignment and deadline, within two days of it
public class DeadlineReminderJob : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly NotificationSignal _signal;
    private readonly ILogger<DeadlineReminderJob> _logger;
    private readonly TimeSpan _interval;

    public DeadlineReminderJob(IServiceScopeFactory scopeFactory, NotificationSignal signal, IConfiguration configuration, ILogger<DeadlineReminderJob> logger)
    {
        _scopeFactory = scopeFactory;
        _signal = signal;
        _logger = logger;
        _interval = TimeSpan.FromSeconds(Math.Max(1, configuration.GetValue<int>("Notifications:ReminderIntervalSeconds", 900)));
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using IServiceScope scope = _scopeFactory.CreateScope();
                BiitDbContext db = scope.ServiceProvider.GetRequiredService<BiitDbContext>();

                // ? Safe to repeat: the procedure records each (assignment, deadline) pair in DEADLINE_REMINDER
                // ORIGINAL LINQ (kept for reference)
                // int before = await db.Notifications.AsNoTracking().CountAsync(n => n.EventType == NotificationEvents.DueReminder, stoppingToken);
                List<int> beforeCounts = await db.Database
                    .SqlQuery<int>($@"SELECT COUNT(*) AS Value FROM dbo.NOTIFICATION WHERE event_type = {NotificationEvents.DueReminder}")
                    .ToListAsync(stoppingToken);
                int before = beforeCounts[0];
                await db.Database.ExecuteSqlRawAsync("EXEC dbo.usp_SendDueReminders", stoppingToken);
                // ORIGINAL LINQ (kept for reference)
                // int sent = await db.Notifications.AsNoTracking().CountAsync(n => n.EventType == NotificationEvents.DueReminder, stoppingToken) - before;
                List<int> afterCounts = await db.Database
                    .SqlQuery<int>($@"SELECT COUNT(*) AS Value FROM dbo.NOTIFICATION WHERE event_type = {NotificationEvents.DueReminder}")
                    .ToListAsync(stoppingToken);
                int sent = afterCounts[0] - before;
                if (sent > 0)
                {
                    _logger.LogInformation("Sent {Count} deadline reminders", sent);
                    _signal.Wake();
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "Deadline reminder job failed; will retry");
            }

            try
            {
                await Task.Delay(_interval, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }
}
