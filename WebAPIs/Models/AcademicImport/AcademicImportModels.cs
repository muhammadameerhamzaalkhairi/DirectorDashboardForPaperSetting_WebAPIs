using System.ComponentModel.DataAnnotations;

namespace WebAPIs.Models.AcademicImport;

// * Row status values shown in the preview
public static class PreviewRowStatus
{
    // ? Will be added on publish
    public const string New = "new";

    // ? Already in the database; publish reuses it and does not change it
    public const string Existing = "existing";

    // ? UserRoles only: a privileged role (HOD, DIRECTOR, DATA_CELL) that the Director grants after publish
    public const string Request = "request";

    // ? Must be fixed or removed before publish
    public const string Error = "error";
}

// * A problem or note attached to one cell or to the whole row (Column is null)
public class PreviewMessage
{
    public string? Column { get; set; }

    public string Message { get; set; } = "";

    public PreviewMessage()
    {
    }

    public PreviewMessage(string? column, string message)
    {
        Column = column;
        Message = message;
    }
}

// * One workbook row in the editable preview
public class PreviewRowResponse
{
    public int RowNumber { get; set; }

    public string Status { get; set; } = PreviewRowStatus.New;

    // ? Cell text by column name; the Accounts password column is never included
    public Dictionary<string, string> Values { get; set; } = new Dictionary<string, string>();

    // ? Accounts only: whether an initial password was supplied (the value itself is never returned)
    public bool? PasswordProvided { get; set; }

    public List<PreviewMessage> Errors { get; set; } = new List<PreviewMessage>();

    public List<PreviewMessage> Warnings { get; set; } = new List<PreviewMessage>();
}

// * One sheet in the preview with its counts
public class PreviewSheetResponse
{
    public string Name { get; set; } = "";

    public bool PresentInFile { get; set; }

    public List<string> Columns { get; set; } = new List<string>();

    public int RowCount { get; set; }

    public int NewCount { get; set; }

    public int ExistingCount { get; set; }

    public int ErrorCount { get; set; }

    public int WarningCount { get; set; }

    public List<PreviewRowResponse> Rows { get; set; } = new List<PreviewRowResponse>();
}

public class PreviewSummaryResponse
{
    public int SheetCount { get; set; }

    public int TotalRows { get; set; }

    public int NewRows { get; set; }

    public int ExistingRows { get; set; }

    public int ErrorRows { get; set; }

    public int WarningRows { get; set; }
}

// * The whole editable preview returned after upload and after every edit
public class AcademicWorkbookPreviewResponse
{
    public Guid PreviewId { get; set; }

    public string FileName { get; set; } = "";

    public long FileSizeBytes { get; set; }

    public DateTime UploadedAtUtc { get; set; }

    public DateTime ExpiresAtUtc { get; set; }

    // ? True only when there are no workbook or row errors
    public bool CanPublish { get; set; }

    // ? Set once the preview has been published; the preview can no longer be edited
    public PublishResultResponse? PublishResult { get; set; }

    public PreviewSummaryResponse Summary { get; set; } = new PreviewSummaryResponse();

    public List<string> WorkbookErrors { get; set; } = new List<string>();

    public List<PreviewSheetResponse> Sheets { get; set; } = new List<PreviewSheetResponse>();
}

// * A privileged role requested in UserRoles; the Director grants it after publish
public class RoleRequestResponse
{
    public string StaffNumber { get; set; } = "";

    public string RoleCode { get; set; } = "";

    public string? DepartmentCode { get; set; }
}

// * Result of publishing a preview
public class PublishResultResponse
{
    public Guid PreviewId { get; set; }

    public int ImportBatchId { get; set; }

    // ? Records the database added, including course outlines created from the workbook
    public int RecordsAdded { get; set; }

    public int FileAssetId { get; set; }

    public DateTime PublishedAtUtc { get; set; }

    // ? True when this response repeats an earlier successful publish of the same preview
    public bool AlreadyPublished { get; set; }

    public List<RoleRequestResponse> RoleRequests { get; set; } = new List<RoleRequestResponse>();
}

// * PUT body for editing one preview row
// ? Only the columns sent are changed. For Accounts, "password" sets a new initial password (write-only).
public class UpdatePreviewRowRequest
{
    [Required]
    [MinLength(1, ErrorMessage = "Send at least one column to change.")]
    public Dictionary<string, string?> Values { get; set; } = new Dictionary<string, string?>();
}
