using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using WebAPIs.Data;
using WebAPIs.Errors;
using WebAPIs.Models;
using WebAPIs.Models.Notifications;
using WebAPIs.Services.Auth;
using WebAPIs.Services.Common;

namespace WebAPIs.Services.Notifications;

// * A user's notifications, manual reminders, and the new-comment notifications
// ? Notifications are stored in NOTIFICATION; NotificationDispatcher pushes new rows live over SignalR.
public class NotificationService
{
    private const int PreviewLength = 80;

    private readonly BiitDbContext _db;
    private readonly NotificationSignal _signal;
    private readonly DirectorAuthority _directorAuthority;
    private readonly ILogger<NotificationService> _logger;

    public NotificationService(BiitDbContext db, NotificationSignal signal, DirectorAuthority directorAuthority, ILogger<NotificationService> logger)
    {
        _db = db;
        _signal = signal;
        _directorAuthority = directorAuthority;
        _logger = logger;
    }

    // * The latest 100 notifications of this user (same rule as dbo.usp_GetNotifications)
    public async Task<NotificationListResponse> ListAsync(ActorContext actor, bool unreadOnly)
    {
        NotificationListResponse response = new NotificationListResponse();
        // ORIGINAL LINQ (kept for reference)
        // response.UnreadCount = await _db.Notifications.AsNoTracking().CountAsync(n => n.RecipientUserId == actor.UserId && n.ReadAt == null);
        // response.Items = await _db.Notifications.AsNoTracking()
        //     .Where(n => n.RecipientUserId == actor.UserId && (!unreadOnly || n.ReadAt == null))
        //     .OrderByDescending(n => n.NotificationId)
        //     .Take(100)
        //     .Select(n => new NotificationResponse
        //     {
        //         NotificationId = n.NotificationId,
        //         EventType = n.EventType,
        //         Message = n.MessageText,
        //         PaperId = n.PaperId,
        //         CreatedAtUtc = DateTime.SpecifyKind(n.CreatedAt, DateTimeKind.Utc),
        //         ReadAtUtc = n.ReadAt == null ? null : DateTime.SpecifyKind(n.ReadAt.Value, DateTimeKind.Utc),
        //         Popup = n.EventType == NotificationEvents.NewComment
        //     })
        //     .ToListAsync();
        List<int> unreadCounts = await _db.Database
            .SqlQuery<int>($@"
                SELECT COUNT(*) AS Value
                FROM dbo.NOTIFICATION
                WHERE recipient_user_id = {actor.UserId} AND read_at IS NULL")
            .ToListAsync();
        response.UnreadCount = unreadCounts[0];

        // ? Popup is decided in SQL, so event_type is compared with the database's case-insensitive collation
        response.Items = await _db.Database
            .SqlQuery<NotificationResponse>($@"
                SELECT TOP (100)
                    notification_id AS NotificationId,
                    event_type AS EventType,
                    message_text AS Message,
                    paper_id AS PaperId,
                    created_at AS CreatedAtUtc,
                    read_at AS ReadAtUtc,
                    CAST(CASE WHEN event_type = {NotificationEvents.NewComment} THEN 1 ELSE 0 END AS bit) AS Popup
                FROM dbo.NOTIFICATION
                WHERE recipient_user_id = {actor.UserId}
                    AND ({unreadOnly} = 0 OR read_at IS NULL)
                ORDER BY notification_id DESC")
            .ToListAsync();

        // * The database stores UTC; mark the times as UTC so the JSON ends with Z
        foreach (NotificationResponse item in response.Items)
        {
            item.CreatedAtUtc = DateTime.SpecifyKind(item.CreatedAtUtc, DateTimeKind.Utc);
            if (item.ReadAtUtc != null)
            {
                item.ReadAtUtc = DateTime.SpecifyKind(item.ReadAtUtc.Value, DateTimeKind.Utc);
            }
        }

        return response;
    }

    // * Mark one of the user's own notifications as read (dbo.usp_MarkNotificationRead)
    public async Task MarkReadAsync(ActorContext actor, int notificationId)
    {
        // ORIGINAL LINQ (kept for reference)
        // bool owned = await _db.Notifications.AsNoTracking().AnyAsync(n => n.NotificationId == notificationId && n.RecipientUserId == actor.UserId);
        List<bool> ownedRows = await _db.Database
            .SqlQuery<bool>($@"
                SELECT CAST(CASE WHEN EXISTS (
                    SELECT 1 FROM dbo.NOTIFICATION
                    WHERE notification_id = {notificationId} AND recipient_user_id = {actor.UserId}
                ) THEN 1 ELSE 0 END AS bit) AS Value")
            .ToListAsync();
        bool owned = ownedRows[0];
        if (!owned)
        {
            throw new ApiException(StatusCodes.Status404NotFound, ErrorCodes.NotFound, "Notification not found.");
        }

        await StoredProcedure.ExecuteAsync(_db, "dbo.usp_MarkNotificationRead",
            new SqlParameter("@ActorId", SqlDbType.Int) { Value = actor.UserId },
            new SqlParameter("@NotificationId", SqlDbType.Int) { Value = notificationId });
    }

    public async Task<int> MarkAllReadAsync(ActorContext actor)
    {
        // ? Only this user's unread rows
        // ORIGINAL LINQ (kept for reference)
        // return await _db.Notifications
        //     .Where(n => n.RecipientUserId == actor.UserId && n.ReadAt == null)
        //     .ExecuteUpdateAsync(setters => setters.SetProperty(n => n.ReadAt, DateTime.UtcNow));
        // * Returns the number of rows changed; read_at is datetime2(0), so SQL Server rounds the time to the second
        DateTime readAtUtc = DateTime.UtcNow;
        return await _db.Database.ExecuteSqlInterpolatedAsync($@"
            UPDATE dbo.NOTIFICATION
            SET read_at = {readAtUtc}
            WHERE recipient_user_id = {actor.UserId} AND read_at IS NULL");
    }

    // * Director (or Acting Director) reminds the setter of one pending paper (dbo.usp_RemindPaperSetter)
    public async Task RemindSetterAsync(ActorContext actor, int paperId)
    {
        int? delegationId = await _directorAuthority.RequireAsync(actor);
        // ORIGINAL LINQ (kept for reference)
        // bool pending = await _db.PaperAssignments.AsNoTracking()
        //     .AnyAsync(a => a.PaperId == paperId && a.EndedAt == null && a.Paper.DeletedAt == null
        //         && (a.Paper.WorkflowStatus == "ASSIGNED" || a.Paper.WorkflowStatus == "DRAFT" || a.Paper.WorkflowStatus == "CHANGES_REQUESTED"));
        List<bool> pendingRows = await _db.Database
            .SqlQuery<bool>($@"
                SELECT CAST(CASE WHEN EXISTS (
                    SELECT 1
                    FROM dbo.PAPER_ASSIGNMENT AS a
                    INNER JOIN dbo.PAPER AS p ON p.paper_id = a.paper_id
                    WHERE a.paper_id = {paperId} AND a.ended_at IS NULL AND p.deleted_at IS NULL
                        AND p.workflow_status IN (N'ASSIGNED', N'DRAFT', N'CHANGES_REQUESTED')
                ) THEN 1 ELSE 0 END AS bit) AS Value")
            .ToListAsync();
        bool pending = pendingRows[0];
        if (!pending)
        {
            throw new ApiException(StatusCodes.Status409Conflict, ErrorCodes.Conflict, "This paper has no pending setter to remind.");
        }

        await StoredProcedure.ExecuteAsync(_db, "dbo.usp_RemindPaperSetter",
            new SqlParameter("@ActorId", SqlDbType.Int) { Value = actor.UserId },
            new SqlParameter("@PaperId", SqlDbType.Int) { Value = paperId },
            new SqlParameter("@DelegationId", SqlDbType.Int) { Value = (object?)delegationId ?? DBNull.Value });
        _signal.Wake();
        _logger.LogInformation("User {UserId} reminded the setter of paper {PaperId}", actor.UserId, paperId);
    }

    // * NEW_COMMENT for the people involved: the paper's setter and the author of the comment being answered
    // ! Never the commenter; one notification per person
    public async Task NotifyNewCommentAsync(int commentId)
    {
        // ORIGINAL LINQ (kept for reference)
        // var comment = await _db.Comments.AsNoTracking()
        //     .Where(c => c.CommentId == commentId)
        //     .Select(c => new
        //     {
        //         c.CommentId,
        //         c.AuthorUserId,
        //         AuthorName = c.AuthorUser.FullName,
        //         c.CommentText,
        //         c.PaperItemId,
        //         c.ParentCommentId,
        //         c.PaperVersion.PaperId,
        //         CourseCode = c.PaperVersion.Paper.CourseExam.Offering.Course.CourseCode,
        //         ExamType = c.PaperVersion.Paper.CourseExam.ExamCycle.ExamType,
        //         QuestionNumber = c.PaperItem == null ? (int?)null : c.PaperItem.SortOrder
        //     })
        //     .FirstAsync();
        List<NewCommentRow> commentRows = await _db.Database
            .SqlQuery<NewCommentRow>($@"
                SELECT TOP (1)
                    c.comment_id AS CommentId,
                    c.author_user_id AS AuthorUserId,
                    u.full_name AS AuthorName,
                    c.comment_text AS CommentText,
                    c.paper_item_id AS PaperItemId,
                    c.parent_comment_id AS ParentCommentId,
                    v.paper_id AS PaperId,
                    course.course_code AS CourseCode,
                    cycle.exam_type AS ExamType,
                    item.sort_order AS QuestionNumber
                FROM dbo.COMMENT AS c
                INNER JOIN dbo.APP_USER AS u ON u.user_id = c.author_user_id
                INNER JOIN dbo.PAPER_VERSION AS v ON v.paper_version_id = c.paper_version_id
                INNER JOIN dbo.PAPER AS p ON p.paper_id = v.paper_id
                INNER JOIN dbo.COURSE_EXAM AS ce ON ce.course_exam_id = p.course_exam_id
                INNER JOIN dbo.COURSE_OFFERING AS o ON o.offering_id = ce.offering_id
                INNER JOIN dbo.COURSE AS course ON course.course_id = o.course_id
                INNER JOIN dbo.EXAM_CYCLE AS cycle ON cycle.exam_cycle_id = ce.exam_cycle_id
                LEFT JOIN dbo.PAPER_ITEM AS item ON item.paper_item_id = c.paper_item_id
                WHERE c.comment_id = {commentId}")
            .ToListAsync();
        // ? First() throws when the comment does not exist, as FirstAsync did
        NewCommentRow comment = commentRows.First();

        HashSet<int> recipients = new HashSet<int>();
        // ORIGINAL LINQ (kept for reference)
        // int? setter = await _db.PaperAssignments.AsNoTracking()
        //     .Where(a => a.PaperId == comment.PaperId && a.EndedAt == null)
        //     .Select(a => (int?)a.SetterUserId)
        //     .FirstOrDefaultAsync();
        List<int?> setterRows = await _db.Database
            .SqlQuery<int?>($@"
                SELECT TOP (1) setter_user_id AS Value
                FROM dbo.PAPER_ASSIGNMENT
                WHERE paper_id = {comment.PaperId} AND ended_at IS NULL")
            .ToListAsync();
        int? setter = setterRows.Count > 0 ? setterRows[0] : null;
        if (setter != null)
        {
            recipients.Add(setter.Value);
        }

        // ? A reply also reaches whoever wrote the comment it answers, and the thread's first comment
        int? parentId = comment.ParentCommentId;
        int hops = 0;
        while (parentId != null && hops < 20)
        {
            // ORIGINAL LINQ (kept for reference)
            // var parent = await _db.Comments.AsNoTracking().Where(c => c.CommentId == parentId).Select(c => new { c.AuthorUserId, c.ParentCommentId }).FirstOrDefaultAsync();
            List<ParentCommentRow> parentRows = await _db.Database
                .SqlQuery<ParentCommentRow>($@"
                    SELECT TOP (1) author_user_id AS AuthorUserId, parent_comment_id AS ParentCommentId
                    FROM dbo.COMMENT
                    WHERE comment_id = {parentId}")
                .ToListAsync();
            ParentCommentRow? parent = parentRows.Count > 0 ? parentRows[0] : null;
            if (parent == null)
            {
                break;
            }

            recipients.Add(parent.AuthorUserId);
            parentId = parent.ParentCommentId;
            hops++;
        }

        recipients.Remove(comment.AuthorUserId);
        if (recipients.Count == 0)
        {
            return;
        }

        string where = comment.PaperItemId == null ? "the paper" : $"Q{comment.QuestionNumber}";
        string kind = comment.ParentCommentId == null ? "commented on" : "replied about";
        string preview = comment.CommentText.Length > PreviewLength ? comment.CommentText.Substring(0, PreviewLength) + "..." : comment.CommentText;
        string message = $"{comment.AuthorName} {kind} {where} of {comment.CourseCode} {comment.ExamType}: \"{preview}\"";

        DateTime now = DateTime.UtcNow;
        // ORIGINAL LINQ (kept for reference)
        // foreach (int recipient in recipients)
        // {
        //     _db.Notifications.Add(new Notification
        //     {
        //         RecipientUserId = recipient,
        //         PaperId = comment.PaperId,
        //         EventType = NotificationEvents.NewComment,
        //         MessageText = message,
        //         CreatedAt = now
        //     });
        // }
        //
        // await _db.SaveChangesAsync();
        // * All notifications are saved together or not at all, as SaveChanges did
        try
        {
            await using var transaction = await _db.Database.BeginTransactionAsync();
            foreach (int recipient in recipients)
            {
                await _db.Database.ExecuteSqlInterpolatedAsync($@"
                    INSERT INTO dbo.NOTIFICATION (recipient_user_id, paper_id, delegation_id, event_type, message_text, created_at, read_at)
                    VALUES ({recipient}, {comment.PaperId}, NULL, {NotificationEvents.NewComment}, {message}, {now}, NULL)");
            }

            await transaction.CommitAsync();
        }
        catch (SqlException exception)
        {
            // ? SaveChanges reported database errors as DbUpdateException; ERROR_LOG keeps the same message
            throw new DbUpdateException("An error occurred while saving the entity changes. See the inner exception for details.", exception);
        }

        _signal.Wake();
        _logger.LogInformation("Comment {CommentId} notified {Count} recipient(s)", commentId, recipients.Count);
    }

    // * The new comment with what the message needs
    private class NewCommentRow
    {
        public int CommentId { get; set; }

        public int AuthorUserId { get; set; }

        public string AuthorName { get; set; } = null!;

        public string CommentText { get; set; } = null!;

        public int? PaperItemId { get; set; }

        public int? ParentCommentId { get; set; }

        public int PaperId { get; set; }

        public string CourseCode { get; set; } = null!;

        public string ExamType { get; set; } = null!;

        public int? QuestionNumber { get; set; }
    }

    // * One earlier comment of the thread
    private class ParentCommentRow
    {
        public int AuthorUserId { get; set; }

        public int? ParentCommentId { get; set; }
    }
}
