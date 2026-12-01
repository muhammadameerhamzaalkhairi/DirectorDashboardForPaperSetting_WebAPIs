namespace WebAPIs.Models.Datesheets;

// * What the API read from the datesheet's first worksheet, and the deadline it derived
public class DatesheetPreviewResponse
{
    public Guid PreviewId { get; set; }

    public string FileName { get; set; } = "";

    public DateTime UploadedAtUtc { get; set; }

    public DateTime ExpiresAtUtc { get; set; }

    // ? Name of the first worksheet, where every value is read from
    public string FirstWorksheet { get; set; } = "";

    // ? Row 2 as written, for example "Mid Exam Date Fall Semester (2026)"
    public string HeadingText { get; set; } = "";

    public string? SessionName { get; set; }

    public string? ExamType { get; set; }

    // ? From cell B6, written as yyyy-MM-dd
    public string? FirstExamDate { get; set; }

    public string? FirstExamDay { get; set; }

    // ? From A3 ("Time: 9:00 AM - ..."), written as HH:mm Pakistan time
    public string? FirstExamStartTime { get; set; }

    // ? Two calendar days before the first exam starts, in Pakistan time and in UTC
    public string? SubmissionDueAtLocal { get; set; }

    public DateTime? SubmissionDueAtUtc { get; set; }

    public string TimeZone { get; set; } = "";

    public int? SessionId { get; set; }

    // ? Null when the cycle does not exist yet; Confirm & Set Current creates it
    public int? ExamCycleId { get; set; }

    // ? The exam that is current now, before confirming
    public CurrentExamResponse CurrentExam { get; set; } = new CurrentExamResponse();

    public bool CanConfirm { get; set; }

    public List<string> Errors { get; set; } = new List<string>();

    public List<string> Warnings { get; set; } = new List<string>();

    public DatesheetConfirmResponse? ConfirmResult { get; set; }
}

// * Result of Confirm & Set Current
public class DatesheetConfirmResponse
{
    public Guid PreviewId { get; set; }

    public int DatesheetId { get; set; }

    public int RevisionNumber { get; set; }

    public int ExamCycleId { get; set; }

    public bool ExamCycleCreated { get; set; }

    public DateTime ConfirmedAtUtc { get; set; }

    // ? True when this response repeats an earlier confirmation of the same preview
    public bool AlreadyConfirmed { get; set; }

    public CurrentExamResponse CurrentExam { get; set; } = new CurrentExamResponse();
}

// * The exam every role works on by default
public class CurrentExamResponse
{
    // ? False until Data Cell confirms a datesheet
    public bool IsSet { get; set; }

    public int? ExamCycleId { get; set; }

    public int? DatesheetId { get; set; }

    public int? RevisionNumber { get; set; }

    public string? SessionName { get; set; }

    public string? ExamType { get; set; }

    public string? FirstExamDate { get; set; }

    public DateTime? SubmissionDueAtUtc { get; set; }

    public string? SubmissionDueAtLocal { get; set; }

    public DateTime? SetAtUtc { get; set; }
}
