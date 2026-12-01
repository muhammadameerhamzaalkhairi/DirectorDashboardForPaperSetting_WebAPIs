using System.Data;
using System.Data.Common;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using WebAPIs.Data;
using WebAPIs.Errors;
using WebAPIs.Models.Auth;
using WebAPIs.Models.Printing;
using WebAPIs.Services.Auth;
using WebAPIs.Services.Common;

namespace WebAPIs.Services.Printing;

// * Approved-paper PDF: generate from the exact approved revision, list exports, download, and the handover summary
// ? Content comes only from dbo.usp_GetApprovedPrintContent, keyed by the Director's approval review,
// ? so the client cannot pick another revision or image. Each PDF is recorded by dbo.usp_RecordPrintExport.
// ! Approved PDFs are for the setter, the department's HOD and the Director (or Acting Director) only.
public class PrintService
{
    private const string PdfFolder = "ApprovedPapers";

    private readonly BiitDbContext _db;
    private readonly FileStorageService _fileStorage;
    private readonly ApprovedPaperPdfBuilder _pdfBuilder;
    private readonly DirectorAuthority _directorAuthority;
    private readonly ILogger<PrintService> _logger;

    public PrintService(BiitDbContext db, FileStorageService fileStorage, ApprovedPaperPdfBuilder pdfBuilder, DirectorAuthority directorAuthority, ILogger<PrintService> logger)
    {
        _db = db;
        _fileStorage = fileStorage;
        _pdfBuilder = pdfBuilder;
        _directorAuthority = directorAuthority;
        _logger = logger;
    }

    // * Build the PDF of the approved revision, store it privately and record the export
    public async Task<PrintExportResponse> GenerateAsync(ActorContext actor, int paperId)
    {
        PaperInfo paper = await LoadPaperAsync(paperId);
        await RequirePdfAccessAsync(actor, paper);

        // ? Same states dbo.usp_RecordPrintExport accepts
        if (paper.WorkflowStatus != "APPROVED" && paper.WorkflowStatus != "RECEIVED")
        {
            throw new ApiException(StatusCodes.Status409Conflict, ErrorCodes.Conflict, $"A PDF can be generated only for an approved paper; this paper is {paper.WorkflowStatus.ToLowerInvariant().Replace('_', ' ')}.");
        }

        ApprovalInfo approval = await FindApprovalAsync(paperId)
            ?? throw new ApiException(StatusCodes.Status409Conflict, ErrorCodes.Conflict, "This paper has no final Director approval yet.");

        PrintContent content = await LoadPrintContentAsync(actor.UserId, approval.ApprovalReviewId);
        byte[] pdf = _pdfBuilder.Build(content);

        // ? usp_RecordPrintExport requires a 32-character lower-case hex key and an upper-case SHA-256
        string storageKey = Guid.NewGuid().ToString("N");
        string checksum = Convert.ToHexString(SHA256.HashData(pdf));
        string relativePath = PdfPath(storageKey);
        await _fileStorage.SaveAtAsync(relativePath, pdf);

        int exportId;
        try
        {
            exportId = await StoredProcedure.ExecuteForIdAsync(_db, "dbo.usp_RecordPrintExport",
                new SqlParameter("@ActorId", SqlDbType.Int) { Value = actor.UserId },
                new SqlParameter("@ApprovalReviewId", SqlDbType.Int) { Value = approval.ApprovalReviewId },
                new SqlParameter("@FileId", SqlDbType.Int) { Value = DBNull.Value },
                new SqlParameter("@StorageKey", SqlDbType.NVarChar, 256) { Value = storageKey },
                new SqlParameter("@Checksum", SqlDbType.VarChar, 64) { Value = checksum });
        }
        catch
        {
            _fileStorage.Delete(relativePath);
            throw;
        }

        _logger.LogInformation("User {UserId} generated PDF export {ExportId} for approval {ReviewId} of paper {PaperId} ({Bytes} bytes)",
            actor.UserId, exportId, approval.ApprovalReviewId, paperId, pdf.Length);
        return (await ListExportsInternalAsync(paperId, paper)).First(e => e.PrintExportId == exportId);
    }

    public async Task<List<PrintExportResponse>> ListExportsAsync(ActorContext actor, int paperId)
    {
        PaperInfo paper = await LoadPaperAsync(paperId);
        await RequirePdfAccessAsync(actor, paper);
        return await ListExportsInternalAsync(paperId, paper);
    }

    // * The stored PDF, after checking it still matches its recorded checksum
    public async Task<StoredPdf> GetExportFileAsync(ActorContext actor, int exportId)
    {
        var export = await _db.PrintExports.AsNoTracking()
            .Where(e => e.PrintExportId == exportId)
            .Select(e => new { e.PrintExportId, PaperId = e.ApprovalReview.ReviewedVersion.PaperId, e.FileAsset.StorageKey, e.FileAsset.Checksum, e.ApprovalReview.ReviewedVersion.RevisionNumber })
            .FirstOrDefaultAsync();
        if (export == null)
        {
            throw new ApiException(StatusCodes.Status404NotFound, ErrorCodes.NotFound, "PDF export not found.");
        }

        PaperInfo paper = await LoadPaperAsync(export.PaperId);
        await RequirePdfAccessAsync(actor, paper);

        string fullPath = _fileStorage.GetFullPath(PdfPath(export.StorageKey));
        if (!File.Exists(fullPath))
        {
            throw new ApiException(StatusCodes.Status404NotFound, ErrorCodes.NotFound, "The PDF file is missing from storage. Generate it again.");
        }

        // ! Never hand out a file that differs from what was recorded
        string actual = Convert.ToHexString(SHA256.HashData(await File.ReadAllBytesAsync(fullPath)));
        if (!string.Equals(actual, export.Checksum, StringComparison.OrdinalIgnoreCase))
        {
            _logger.LogError("PDF export {ExportId} failed its checksum check", exportId);
            throw new ApiException(StatusCodes.Status409Conflict, ErrorCodes.Conflict, "The stored PDF does not match its recorded checksum. Generate it again.");
        }

        return new StoredPdf { FullPath = fullPath, FileName = DownloadName(paper, export.RevisionNumber) };
    }

    // * Approval, PDF exports and sealed receipt of one paper (Data Cell may see this summary, not the PDF)
    public async Task<HandoverStatusResponse> GetHandoverAsync(ActorContext actor, int paperId)
    {
        PaperInfo paper = await LoadPaperAsync(paperId);
        bool dataCell = actor.IsRole(RoleCodes.DataCell);
        if (!dataCell)
        {
            await RequirePdfAccessAsync(actor, paper);
        }

        HandoverStatusResponse status = new HandoverStatusResponse();
        status.PaperId = paperId;
        status.CourseCode = paper.CourseCode;
        status.ExamType = paper.ExamType;
        status.PaperStatus = paper.WorkflowStatus;
        status.Approval = await FindApprovalAsync(paperId);
        status.Exports = await ListExportsInternalAsync(paperId, paper);
        if (dataCell)
        {
            // ? Data Cell sees that a PDF exists, not where to download it
            foreach (PrintExportResponse export in status.Exports)
            {
                export.DownloadUrl = "";
            }
        }

        if (status.Approval != null)
        {
            int reviewId = status.Approval.ApprovalReviewId;
            status.Receipt = await _db.PhysicalReceipts.AsNoTracking()
                .Where(r => r.ApprovalReviewId == reviewId)
                .Select(r => new ReceiptInfo
                {
                    ReceiptId = r.ReceiptId,
                    SealStatus = r.SealStatus,
                    ReceivedBy = r.ReceivedByUser.FullName,
                    DeliveredBy = r.DeliveredByUser.FullName,
                    ReceivedAtUtc = DateTime.SpecifyKind(r.ReceivedAt, DateTimeKind.Utc),
                    Remarks = r.Remarks
                })
                .FirstOrDefaultAsync();
        }

        status.ReceivedByDataCell = status.Receipt != null;
        return status;
    }

    // ---------- Helpers ----------

    public async Task<ApprovalInfo?> FindApprovalAsync(int paperId)
    {
        return await _db.Reviews.AsNoTracking()
            .Where(r => r.ReviewedVersion.PaperId == paperId && r.ReviewStage == "DIRECTOR" && r.Decision == "APPROVED"
                && (r.ReviewedVersion.Paper.WorkflowStatus == "APPROVED" || r.ReviewedVersion.Paper.WorkflowStatus == "RECEIVED" || r.ReviewedVersion.Paper.WorkflowStatus == "ARCHIVED"))
            .OrderByDescending(r => r.ReviewId)
            .Select(r => new ApprovalInfo
            {
                ApprovalReviewId = r.ReviewId,
                PaperVersionId = r.ReviewedVersionId,
                RevisionNumber = r.ReviewedVersion.RevisionNumber,
                ApprovedBy = r.ReviewerUser.FullName,
                ApprovedByActingDirector = r.DelegationId != null,
                ApprovedAtUtc = DateTime.SpecifyKind(r.ReviewedAt, DateTimeKind.Utc)
            })
            .FirstOrDefaultAsync();
    }

    private async Task<List<PrintExportResponse>> ListExportsInternalAsync(int paperId, PaperInfo paper)
    {
        var rows = await _db.PrintExports.AsNoTracking()
            .Where(e => e.ApprovalReview.ReviewedVersion.PaperId == paperId)
            .OrderByDescending(e => e.PrintExportId)
            .Select(e => new
            {
                e.PrintExportId,
                e.ApprovalReviewId,
                e.ApprovalReview.ReviewedVersionId,
                e.ApprovalReview.ReviewedVersion.RevisionNumber,
                e.FileAsset.StorageKey,
                e.FileAsset.Checksum,
                e.RequestedByUser.FullName,
                e.GeneratedAt
            })
            .ToListAsync();

        List<PrintExportResponse> exports = new List<PrintExportResponse>();
        foreach (var row in rows)
        {
            string fullPath = _fileStorage.GetFullPath(PdfPath(row.StorageKey));
            exports.Add(new PrintExportResponse
            {
                PrintExportId = row.PrintExportId,
                ApprovalReviewId = row.ApprovalReviewId,
                PaperVersionId = row.ReviewedVersionId,
                RevisionNumber = row.RevisionNumber,
                FileName = DownloadName(paper, row.RevisionNumber),
                SizeBytes = File.Exists(fullPath) ? new FileInfo(fullPath).Length : 0,
                Checksum = row.Checksum,
                GeneratedBy = row.FullName,
                GeneratedAtUtc = DateTime.SpecifyKind(row.GeneratedAt, DateTimeKind.Utc),
                DownloadUrl = $"/api/print-exports/{row.PrintExportId}/file"
            });
        }

        return exports;
    }

    // * Five result sets: header, questions, parts, images (all ordered by the procedure)
    private async Task<PrintContent> LoadPrintContentAsync(int actorId, int approvalReviewId)
    {
        PrintContent content = new PrintContent();
        List<(int QuestionVersionId, int? PartId, string StorageKey, string Checksum)> attachments = new List<(int, int?, string, string)>();

        DbConnection connection = _db.Database.GetDbConnection();
        await _db.Database.OpenConnectionAsync();
        try
        {
            using DbCommand command = connection.CreateCommand();
            command.CommandText = "dbo.usp_GetApprovedPrintContent";
            command.CommandType = CommandType.StoredProcedure;
            command.Parameters.Add(new SqlParameter("@ActorId", SqlDbType.Int) { Value = actorId });
            command.Parameters.Add(new SqlParameter("@ApprovalReviewId", SqlDbType.Int) { Value = approvalReviewId });
            using DbDataReader reader = await command.ExecuteReaderAsync();

            // ? Skip any empty result sets until the header row
            while (reader.FieldCount == 0 && await reader.NextResultAsync())
            {
            }

            if (await reader.ReadAsync())
            {
                content.CourseCode = (string)reader["course_code"];
                content.CourseTitle = (string)reader["course_title"];
                content.SessionName = (string)reader["session_name"];
                content.ExamType = (string)reader["exam_type"];
                content.Instructions = reader["instructions"] is DBNull ? null : (string)reader["instructions"];
                content.Marks = (decimal)reader["marks"];
                content.Minutes = (int)reader["minutes"];
            }

            await NextNonEmptyAsync(reader);
            while (await reader.ReadAsync())
            {
                content.Questions.Add(new PrintQuestion { QuestionVersionId = (int)reader["question_version_id"], Prompt = (string)reader["prompt_text"] });
            }

            await NextNonEmptyAsync(reader);
            while (await reader.ReadAsync())
            {
                int questionVersionId = (int)reader["question_version_id"];
                content.Questions.First(q => q.QuestionVersionId == questionVersionId).Parts.Add(new PrintPart
                {
                    PartId = (int)reader["question_part_id"],
                    ParentPartId = reader["parent_part_id"] is DBNull ? null : (int)reader["parent_part_id"],
                    Label = (string)reader["part_label"],
                    Text = (string)reader["part_text"],
                    Marks = reader["marks"] is DBNull ? null : (decimal)reader["marks"]
                });
            }

            await NextNonEmptyAsync(reader);
            while (await reader.ReadAsync())
            {
                attachments.Add(((int)reader["question_version_id"], reader["question_part_id"] is DBNull ? null : (int)reader["question_part_id"],
                    (string)reader["storage_key"], (string)reader["checksum"]));
            }
        }
        finally
        {
            await _db.Database.CloseConnectionAsync();
        }

        // * Images in the procedure's order, each checked against its recorded checksum
        foreach (var attachment in attachments)
        {
            string fullPath = _fileStorage.GetFullPath(attachment.StorageKey);
            byte[] bytes = File.Exists(fullPath) ? await File.ReadAllBytesAsync(fullPath) : Array.Empty<byte>();
            string actual = "sha256:" + Convert.ToHexString(SHA256.HashData(bytes));
            if (bytes.Length == 0 || !string.Equals(actual, attachment.Checksum, StringComparison.OrdinalIgnoreCase))
            {
                throw new ApiException(StatusCodes.Status409Conflict, ErrorCodes.Conflict, "An image of the approved paper is missing or has changed, so the PDF was not generated.");
            }

            content.Questions.First(q => q.QuestionVersionId == attachment.QuestionVersionId).Images.Add(new PrintImage { PartId = attachment.PartId, Bytes = bytes });
        }

        return content;
    }

    private static async Task NextNonEmptyAsync(DbDataReader reader)
    {
        while (await reader.NextResultAsync())
        {
            if (reader.FieldCount > 0)
            {
                return;
            }
        }
    }

    // ! Setter, the department's HOD, or the Director / Acting Director
    private async Task RequirePdfAccessAsync(ActorContext actor, PaperInfo paper)
    {
        if (await _directorAuthority.HasAuthorityAsync(actor))
        {
            return;
        }

        if (actor.IsRole(RoleCodes.Hod) && (actor.DepartmentId == null || actor.DepartmentId == paper.LeadDepartmentId))
        {
            return;
        }

        if (actor.IsRole(RoleCodes.Teacher) && paper.SetterUserId == actor.UserId)
        {
            return;
        }

        throw new ApiException(StatusCodes.Status403Forbidden, ErrorCodes.Forbidden, "Approved papers are available only to the setter, the department's HOD and the Director.");
    }

    private async Task<PaperInfo> LoadPaperAsync(int paperId)
    {
        PaperInfo? paper = await _db.Papers.AsNoTracking()
            .Where(p => p.PaperId == paperId && p.DeletedAt == null)
            .Select(p => new PaperInfo
            {
                PaperId = p.PaperId,
                WorkflowStatus = p.WorkflowStatus,
                LeadDepartmentId = p.CourseExam.Offering.LeadDepartmentId,
                CourseCode = p.CourseExam.Offering.Course.CourseCode,
                SessionName = p.CourseExam.Offering.Session.SessionName,
                ExamType = p.CourseExam.ExamCycle.ExamType,
                SetterUserId = _db.PaperAssignments.Where(a => a.PaperId == p.PaperId && a.EndedAt == null).Select(a => (int?)a.SetterUserId).FirstOrDefault()
            })
            .FirstOrDefaultAsync();
        if (paper == null)
        {
            throw new ApiException(StatusCodes.Status404NotFound, ErrorCodes.NotFound, "Paper not found.");
        }

        return paper;
    }

    private static string PdfPath(string storageKey)
    {
        return $"{PdfFolder}/{storageKey}.pdf";
    }

    private static string DownloadName(PaperInfo paper, int revision)
    {
        string name = $"{paper.CourseCode}_{paper.SessionName}_{paper.ExamType}_rev{revision}.pdf";
        return Regex.Replace(name, @"[^A-Za-z0-9_.-]", "-");
    }

    public class PaperInfo
    {
        public int PaperId { get; set; }
        public string WorkflowStatus { get; set; } = "";
        public int LeadDepartmentId { get; set; }
        public string CourseCode { get; set; } = "";
        public string SessionName { get; set; } = "";
        public string ExamType { get; set; } = "";
        public int? SetterUserId { get; set; }
    }
}

// * A stored PDF ready to stream
public class StoredPdf
{
    public string FullPath { get; set; } = "";
    public string FileName { get; set; } = "";
}
