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
        var papers = await _db.Papers.AsNoTracking()
            .Where(p => p.DeletedAt == null && p.WorkflowStatus == "APPROVED")
            .Select(p => new
            {
                p.PaperId,
                p.CourseExam.Offering.Course.CourseCode,
                p.CourseExam.Offering.Course.CourseTitle,
                p.CourseExam.Offering.Session.SessionName,
                p.CourseExam.ExamCycle.ExamType,
                Setter = _db.PaperAssignments.Where(a => a.PaperId == p.PaperId && a.EndedAt == null).Select(a => new { a.SetterUserId, a.SetterUser.FullName }).FirstOrDefault()
            })
            .ToListAsync();

        List<PendingReceiptItem> pending = new List<PendingReceiptItem>();
        foreach (var paper in papers)
        {
            ApprovalInfo? approval = await _printService.FindApprovalAsync(paper.PaperId);
            if (approval == null)
            {
                continue;
            }

            pending.Add(new PendingReceiptItem
            {
                PaperId = paper.PaperId,
                ApprovalReviewId = approval.ApprovalReviewId,
                CourseCode = paper.CourseCode,
                CourseTitle = paper.CourseTitle,
                SessionName = paper.SessionName,
                ExamType = paper.ExamType,
                SetterUserId = paper.Setter?.SetterUserId ?? 0,
                SetterName = paper.Setter?.FullName ?? "",
                ApprovedAtUtc = approval.ApprovedAtUtc,
                PdfGenerated = await _db.PrintExports.AsNoTracking().AnyAsync(e => e.ApprovalReviewId == approval.ApprovalReviewId)
            });
        }

        return pending.OrderBy(p => p.ApprovedAtUtc).ToList();
    }

    // * Record the sealed packet once
    public async Task<ReceiptResponse> RecordAsync(ActorContext actor, RecordReceiptRequest request)
    {
        var paper = await _db.Papers.AsNoTracking()
            .Where(p => p.PaperId == request.PaperId && p.DeletedAt == null)
            .Select(p => new { p.PaperId, p.WorkflowStatus, Setter = _db.PaperAssignments.Where(a => a.PaperId == p.PaperId && a.EndedAt == null).Select(a => (int?)a.SetterUserId).FirstOrDefault() })
            .FirstOrDefaultAsync();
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
        bool deliveredByActive = await _db.AppUsers.AsNoTracking().AnyAsync(u => u.UserId == deliveredBy && u.IsActive);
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
        List<int> paperIds = await _db.PhysicalReceipts.AsNoTracking()
            .Where(r => r.ApprovalReview.ReviewedVersion.Paper.DeletedAt == null)
            .Select(r => r.ApprovalReview.ReviewedVersion.PaperId)
            .Distinct()
            .ToListAsync();

        List<HandoverStatusResponse> received = new List<HandoverStatusResponse>();
        foreach (int paperId in paperIds)
        {
            received.Add(await _printService.GetHandoverAsync(actor, paperId));
        }

        return received.OrderByDescending(r => r.Receipt?.ReceivedAtUtc).ToList();
    }
}
