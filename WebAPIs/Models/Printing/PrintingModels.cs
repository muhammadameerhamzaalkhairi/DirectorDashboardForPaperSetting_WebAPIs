using System.ComponentModel.DataAnnotations;

namespace WebAPIs.Models.Printing;

// * One generated PDF of an approved revision
public class PrintExportResponse
{
    public int PrintExportId { get; set; }

    public int ApprovalReviewId { get; set; }

    public int PaperVersionId { get; set; }

    public int RevisionNumber { get; set; }

    public string FileName { get; set; } = "";

    public long SizeBytes { get; set; }

    // ? SHA-256 of the PDF bytes, re-checked on every download
    public string Checksum { get; set; } = "";

    public string GeneratedBy { get; set; } = "";

    public DateTime GeneratedAtUtc { get; set; }

    public string DownloadUrl { get; set; } = "";
}

public class ApprovalInfo
{
    public int ApprovalReviewId { get; set; }

    public int PaperVersionId { get; set; }

    public int RevisionNumber { get; set; }

    public string ApprovedBy { get; set; } = "";

    public bool ApprovedByActingDirector { get; set; }

    public DateTime ApprovedAtUtc { get; set; }
}

public class ReceiptInfo
{
    public int ReceiptId { get; set; }

    public string SealStatus { get; set; } = "";

    public string ReceivedBy { get; set; } = "";

    public string DeliveredBy { get; set; } = "";

    public DateTime ReceivedAtUtc { get; set; }

    public string? Remarks { get; set; }
}

// * Approval, PDF export and receipt of one paper: three separate events
public class HandoverStatusResponse
{
    public int PaperId { get; set; }

    public string CourseCode { get; set; } = "";

    public string ExamType { get; set; } = "";

    public string PaperStatus { get; set; } = "";

    // ? True once Data Cell has recorded the sealed packet ("Received by Data Cell")
    public bool ReceivedByDataCell { get; set; }

    public ApprovalInfo? Approval { get; set; }

    public List<PrintExportResponse> Exports { get; set; } = new List<PrintExportResponse>();

    public ReceiptInfo? Receipt { get; set; }
}

// * Data Cell's pending list: approved papers awaiting the sealed packet
public class PendingReceiptItem
{
    public int PaperId { get; set; }

    public int ApprovalReviewId { get; set; }

    public string CourseCode { get; set; } = "";

    public string CourseTitle { get; set; } = "";

    public string SessionName { get; set; } = "";

    public string ExamType { get; set; } = "";

    public int SetterUserId { get; set; }

    public string SetterName { get; set; } = "";

    public DateTime ApprovedAtUtc { get; set; }

    public bool PdfGenerated { get; set; }
}

// * POST /api/datacell/receipts
public class RecordReceiptRequest
{
    [Range(1, int.MaxValue)]
    public int PaperId { get; set; }

    // ? Who handed over the sealed packet; defaults to the paper's setter
    public int? DeliveredByUserId { get; set; }

    [MaxLength(1000)]
    public string? Remarks { get; set; }
}

public class ReceiptResponse
{
    public int PaperId { get; set; }

    public string PaperStatus { get; set; } = "";

    public ReceiptInfo Receipt { get; set; } = new ReceiptInfo();
}
