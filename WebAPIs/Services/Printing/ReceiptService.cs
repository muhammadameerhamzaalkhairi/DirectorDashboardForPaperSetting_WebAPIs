using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using WebAPIs.Data;
using WebAPIs.Errors;
using WebAPIs.Models.Printing;
using WebAPIs.Services.Auth;
using WebAPIs.Services.Common;

namespace WebAPIs.Services.Printing;

// * Data Cell's sealed-packet handover: pending list and the one-time receipt
// ? dbo.usp_MarkPaperReceived records the receipt once (unique per approval) and marks the paper RECEIVED.
public class ReceiptService
{
    private readonly BiitDbContext _db;
    private readonly PrintService _printService;
    private readonly ILogger<ReceiptService> _logger;

    public ReceiptService(BiitDbContext db, PrintService printService, ILogger<ReceiptService> logger)
    {
        _db = db;
        _printService = printService;
        _logger = logger;
    }

    // * Approved papers whose sealed packet has not been received yet
    public async Task<List<PendingReceiptItem>> GetPendingAsync()
    {
        // ORIGINAL LINQ (kept for reference)
        // var papers = await _db.Papers.AsNoTracking()
        //     .Where(p => p.DeletedAt == null && p.WorkflowStatus == "APPROVED")
        //     .Select(p => new
        //     {
        //         p.PaperId,
        //         p.CourseExam.Offering.Course.CourseCode,
        //         p.CourseExam.Offering.Course.CourseTitle,
        //         p.CourseExam.Offering.Session.SessionName,
        //         p.CourseExam.ExamCycle.ExamType,
        //         Setter = _db.PaperAssignments.Where(a => a.PaperId == p.PaperId && a.EndedAt == null).Select(a => new { a.SetterUserId, a.SetterUser.FullName }).FirstOrDefault()
        //     })
        //     .ToListAsync();
        List<PendingPaperRow> papers = await _db.Database
            .SqlQuery<PendingPaperRow>($@"
                SELECT
                    p.paper_id AS PaperId,
                    c.course_code AS CourseCode,
                    c.course_title AS CourseTitle,
                    s.session_name AS SessionName,
                    cycle.exam_type AS ExamType,
                    setter.setter_user_id AS SetterUserId,
                    setter.full_name AS SetterName
                FROM dbo.PAPER AS p
                INNER JOIN dbo.COURSE_EXAM AS ce ON ce.course_exam_id = p.course_exam_id
                INNER JOIN dbo.COURSE_OFFERING AS o ON o.offering_id = ce.offering_id
                INNER JOIN dbo.COURSE AS c ON c.course_id = o.course_id
                INNER JOIN dbo.ACADEMIC_SESSION AS s ON s.session_id = o.session_id
                INNER JOIN dbo.EXAM_CYCLE AS cycle ON cycle.exam_cycle_id = ce.exam_cycle_id
                OUTER APPLY (
                    SELECT TOP (1) a.setter_user_id, u.full_name
                    FROM dbo.PAPER_ASSIGNMENT AS a
                    INNER JOIN dbo.APP_USER AS u ON u.user_id = a.setter_user_id
                    WHERE a.paper_id = p.paper_id AND a.ended_at IS NULL
                    ORDER BY a.assignment_id) AS setter
                WHERE p.deleted_at IS NULL AND p.workflow_status = N'APPROVED'")
            .ToListAsync();

        List<PendingReceiptItem> pending = new List<PendingReceiptItem>();
        foreach (PendingPaperRow paper in papers)
        {
            ApprovalInfo? approval = await _printService.FindApprovalAsync(paper.PaperId);
            if (approval == null)
            {
                continue;
            }

            // ORIGINAL LINQ (kept for reference)
            // pending.Add(new PendingReceiptItem
            // {
            //     PaperId = paper.PaperId,
            //     ApprovalReviewId = approval.ApprovalReviewId,
            //     CourseCode = paper.CourseCode,
            //     CourseTitle = paper.CourseTitle,
            //     SessionName = paper.SessionName,
            //     ExamType = paper.ExamType,
            //     SetterUserId = paper.Setter?.SetterUserId ?? 0,
            //     SetterName = paper.Setter?.FullName ?? "",
            //     ApprovedAtUtc = approval.ApprovedAtUtc,
            //     PdfGenerated = await _db.PrintExports.AsNoTracking().AnyAsync(e => e.ApprovalReviewId == approval.ApprovalReviewId)
            // });
            List<bool> pdfRows = await _db.Database
                .SqlQuery<bool>($@"
                    SELECT CAST(CASE WHEN EXISTS (
                        SELECT 1 FROM dbo.PRINT_EXPORT WHERE approval_review_id = {approval.ApprovalReviewId}
                    ) THEN 1 ELSE 0 END AS bit) AS Value")
                .ToListAsync();

            pending.Add(new PendingReceiptItem
            {
                PaperId = paper.PaperId,
                ApprovalReviewId = approval.ApprovalReviewId,
                CourseCode = paper.CourseCode,
                CourseTitle = paper.CourseTitle,
                SessionName = paper.SessionName,
                ExamType = paper.ExamType,
                SetterUserId = paper.SetterUserId ?? 0,
                SetterName = paper.SetterName ?? "",
                ApprovedAtUtc = approval.ApprovedAtUtc,
                PdfGenerated = pdfRows[0]
            });
        }

        return pending.OrderBy(p => p.ApprovedAtUtc).ToList();
    }

    // * Record the sealed packet once
    public async Task<ReceiptResponse> RecordAsync(ActorContext actor, RecordReceiptRequest request)
    {
        // ORIGINAL LINQ (kept for reference)
        // var paper = await _db.Papers.AsNoTracking()
        //     .Where(p => p.PaperId == request.PaperId && p.DeletedAt == null)
        //     .Select(p => new { p.PaperId, p.WorkflowStatus, Setter = _db.PaperAssignments.Where(a => a.PaperId == p.PaperId && a.EndedAt == null).Select(a => (int?)a.SetterUserId).FirstOrDefault() })
        //     .FirstOrDefaultAsync();
        List<ReceivingPaperRow> paperRows = await _db.Database
            .SqlQuery<ReceivingPaperRow>($@"
                SELECT TOP (1)
                    p.paper_id AS PaperId,
                    p.workflow_status AS WorkflowStatus,
                    (SELECT TOP (1) a.setter_user_id
                        FROM dbo.PAPER_ASSIGNMENT AS a
                        WHERE a.paper_id = p.paper_id AND a.ended_at IS NULL) AS Setter
                FROM dbo.PAPER AS p
                WHERE p.paper_id = {request.PaperId} AND p.deleted_at IS NULL")
            .ToListAsync();
        ReceivingPaperRow? paper = paperRows.Count > 0 ? paperRows[0] : null;
        if (paper == null)
        {
            throw new ApiException(StatusCodes.Status404NotFound, ErrorCodes.NotFound, "Paper not found.");
        }

        // ! One receipt per approved paper
        if (paper.WorkflowStatus == "RECEIVED" || paper.WorkflowStatus == "ARCHIVED")
        {
            throw new ApiException(StatusCodes.Status409Conflict, ErrorCodes.Conflict, "The sealed packet for this paper has already been received.");
        }

        ApprovalInfo? approval = await _printService.FindApprovalAsync(paper.PaperId);
        if (paper.WorkflowStatus != "APPROVED" || approval == null)
        {
            throw new ApiException(StatusCodes.Status409Conflict, ErrorCodes.Conflict, "Only an approved paper can be received.");
        }

        int deliveredBy = request.DeliveredByUserId ?? paper.Setter ?? 0;
        // ORIGINAL LINQ (kept for reference)
        // bool deliveredByActive = await _db.AppUsers.AsNoTracking().AnyAsync(u => u.UserId == deliveredBy && u.IsActive);
        List<bool> delivererRows = await _db.Database
            .SqlQuery<bool>($@"
                SELECT CAST(CASE WHEN EXISTS (
                    SELECT 1 FROM dbo.APP_USER WHERE user_id = {deliveredBy} AND is_active = 1
                ) THEN 1 ELSE 0 END AS bit) AS Value")
            .ToListAsync();
        bool deliveredByActive = delivererRows[0];
        if (!deliveredByActive)
        {
            throw new ApiException(StatusCodes.Status400BadRequest, ErrorCodes.ValidationFailed, "Choose the active staff member who delivered the sealed packet.");
        }

        string? remarks = string.IsNullOrWhiteSpace(request.Remarks) ? null : request.Remarks.Trim();
        await StoredProcedure.ExecuteAsync(_db, "dbo.usp_MarkPaperReceived",
            new SqlParameter("@ActorId", SqlDbType.Int) { Value = actor.UserId },
            new SqlParameter("@ApprovalReviewId", SqlDbType.Int) { Value = approval.ApprovalReviewId },
            new SqlParameter("@DeliveredBy", SqlDbType.Int) { Value = deliveredBy },
            new SqlParameter("@Remarks", SqlDbType.NVarChar, -1) { Value = (object?)remarks ?? DBNull.Value });

        _logger.LogInformation("Data Cell user {UserId} received the sealed packet of paper {PaperId} (approval {ReviewId})", actor.UserId, paper.PaperId, approval.ApprovalReviewId);
        HandoverStatusResponse handover = await _printService.GetHandoverAsync(actor, paper.PaperId);
        return new ReceiptResponse { PaperId = paper.PaperId, PaperStatus = handover.PaperStatus, Receipt = handover.Receipt! };
    }

    // * Papers whose sealed packet Data Cell has recorded, newest first
    public async Task<List<HandoverStatusResponse>> GetReceivedAsync(ActorContext actor)
    {
        // ORIGINAL LINQ (kept for reference)
        // List<int> paperIds = await _db.PhysicalReceipts.AsNoTracking()
        //     .Where(r => r.ApprovalReview.ReviewedVersion.Paper.DeletedAt == null)
        //     .Select(r => r.ApprovalReview.ReviewedVersion.PaperId)
        //     .Distinct()
        //     .ToListAsync();
        List<int> paperIds = await _db.Database
            .SqlQuery<int>($@"
                SELECT DISTINCT v.paper_id AS Value
                FROM dbo.PHYSICAL_RECEIPT AS r
                INNER JOIN dbo.REVIEW AS review ON review.review_id = r.approval_review_id
                INNER JOIN dbo.PAPER_VERSION AS v ON v.paper_version_id = review.reviewed_version_id
                INNER JOIN dbo.PAPER AS p ON p.paper_id = v.paper_id
                WHERE p.deleted_at IS NULL")
            .ToListAsync();

        List<HandoverStatusResponse> received = new List<HandoverStatusResponse>();
        foreach (int paperId in paperIds)
        {
            received.Add(await _printService.GetHandoverAsync(actor, paperId));
        }

        return received.OrderByDescending(r => r.Receipt?.ReceivedAtUtc).ToList();
    }

    // * An approved paper with its current setter (both setter columns are null when there is none)
    private class PendingPaperRow
    {
        public int PaperId { get; set; }

        public string CourseCode { get; set; } = null!;

        public string CourseTitle { get; set; } = null!;

        public string SessionName { get; set; } = null!;

        public string ExamType { get; set; } = null!;

        public int? SetterUserId { get; set; }

        public string? SetterName { get; set; }
    }

    // * The paper a sealed packet is being recorded for
    private class ReceivingPaperRow
    {
        public int PaperId { get; set; }

        public string WorkflowStatus { get; set; } = null!;

        public int? Setter { get; set; }
    }
}
