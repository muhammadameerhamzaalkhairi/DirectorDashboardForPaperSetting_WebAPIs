namespace WebAPIs.Models.Notifications;

// * Event types stored in NOTIFICATION.event_type
public static class NotificationEvents
{
    public const string PaperAssigned = "PAPER_ASSIGNED";
    public const string DueReminder = "DUE_REMINDER";
    public const string SetterReminder = "SETTER_REMINDER";
    public const string DeadlineExtended = "DEADLINE_EXTENDED";
    public const string ChangesRequested = "CHANGES_REQUESTED";
    public const string Approved = "APPROVED";
    public const string QuestionAssigned = "QUESTION_ASSIGNED";

    // ? A new comment, reply or question feedback; the frontend shows a popup for it
    public const string NewComment = "NEW_COMMENT";
}

// * One notification, as listed by REST and as pushed live
public class NotificationResponse
{
    public int NotificationId { get; set; }

    public string EventType { get; set; } = "";

    public string Message { get; set; } = "";

    public int? PaperId { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime? ReadAtUtc { get; set; }

    // ? True when the frontend should show an on-screen popup (new comments)
    public bool Popup { get; set; }
}

public class NotificationListResponse
{
    public int UnreadCount { get; set; }

    public List<NotificationResponse> Items { get; set; } = new List<NotificationResponse>();
}
