using System.Data;
using System.Data.Common;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using WebAPIs.Data;
using WebAPIs.Errors;
using WebAPIs.Models.AcademicImport;
using WebAPIs.Services.Auth;
using WebAPIs.Services.Common;

namespace WebAPIs.Services.AcademicImport;

// * Data Cell's academic workbook: upload, review, edit and remove rows, then publish
// ! Preview is read-only for the database and never saves the uploaded file.
// ! Publish stores only a password-free record copy and sends only password hashes to the database.
// ! Never log cell values: the Accounts sheet carries initial passwords.
public class AcademicImportService
{
    public const long MaxFileBytes = 10 * 1024 * 1024;

    // ? Folder under FileStorage for the password-free record copies of published workbooks
    private const string RecordFolder = "AcademicImports";
    private const string XlsxMimeType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    // ? THROW number the publish procedure uses for rows that need correction (it rolls back first)
    private const int SqlWorkbookRejected = 51010;

    // ? Upper limit on row errors returned in one response
    private const int MaxReturnedErrors = 200;

    private readonly BiitDbContext _db;
    private readonly AcademicPreviewStore _previewStore;
    private readonly AcademicWorkbookReader _reader;
    private readonly AcademicWorkbookValidator _validator;
    private readonly PasswordVerifier _passwordVerifier;
    private readonly AcademicPublishPayloadBuilder _payloadBuilder;
    private readonly FileStorageService _fileStorage;
    private readonly ILogger<AcademicImportService> _logger;

    public AcademicImportService(
        BiitDbContext db,
        AcademicPreviewStore previewStore,
        AcademicWorkbookReader reader,
        AcademicWorkbookValidator validator,
        PasswordVerifier passwordVerifier,
        AcademicPublishPayloadBuilder payloadBuilder,
        FileStorageService fileStorage,
        ILogger<AcademicImportService> logger)
    {
        _db = db;
        _previewStore = previewStore;
        _reader = reader;
        _validator = validator;
        _passwordVerifier = passwordVerifier;
        _payloadBuilder = payloadBuilder;
        _fileStorage = fileStorage;
        _logger = logger;
    }

    // * Read an uploaded workbook into a new preview
    public async Task<AcademicWorkbookPreviewResponse> UploadAsync(int userId, IFormFile? file)
    {
        // * Validate the upload before reading it
        if (file == null || file.Length == 0)
        {
            throw new ApiException(StatusCodes.Status400BadRequest, ErrorCodes.ValidationFailed, "Choose the academic workbook (.xlsx) to upload.");
        }

        if (file.Length > MaxFileBytes)
        {
            throw new ApiException(StatusCodes.Status400BadRequest, ErrorCodes.ValidationFailed, "The workbook is larger than 10 MB.");
        }

        string fileName = Path.GetFileName(file.FileName);
        if (!string.Equals(Path.GetExtension(fileName), ".xlsx", StringComparison.OrdinalIgnoreCase))
        {
            throw new ApiException(StatusCodes.Status400BadRequest, ErrorCodes.ValidationFailed, "Upload an Excel workbook saved as .xlsx.");
        }

        // ? Read into memory only; the file is never written to disk
        using MemoryStream buffer = new MemoryStream();
        await file.CopyToAsync(buffer);
        byte[] bytes = buffer.ToArray();

        AcademicWorkbookPreview preview = new AcademicWorkbookPreview();
        preview.PreviewId = Guid.NewGuid();
        preview.OwnerUserId = userId;
        preview.FileName = fileName;
        preview.FileSizeBytes = bytes.Length;
        preview.FileSha256 = Convert.ToHexString(SHA256.HashData(bytes));
        preview.UploadedAtUtc = DateTime.UtcNow;

        try
        {
            using MemoryStream workbookStream = new MemoryStream(bytes, writable: false);
            _reader.Read(workbookStream, preview);
        }
        catch (Exception exception) when (exception is not ApiException)
        {
            // ? ClosedXML throws several exception types for damaged or non-Excel files
            _logger.LogWarning("Uploaded file could not be read as an .xlsx workbook ({ExceptionType})", exception.GetType().Name);
            throw new ApiException(StatusCodes.Status400BadRequest, ErrorCodes.ValidationFailed, "The file could not be read as an Excel .xlsx workbook.");
        }

        _previewStore.Add(preview);
        AcademicWorkbookPreviewResponse response = await ValidateAsync(preview);

        _logger.LogInformation(
            "User {UserId} previewed academic workbook {PreviewId}: {Rows} rows, {Errors} error rows, {WorkbookErrors} workbook errors",
            userId, preview.PreviewId, response.Summary.TotalRows, response.Summary.ErrorRows, response.WorkbookErrors.Count);
        return response;
    }

    public async Task<AcademicWorkbookPreviewResponse> GetAsync(Guid previewId, int userId)
    {
        AcademicWorkbookPreview preview = GetOwnedPreview(previewId, userId);
        return await ValidateAsync(preview);
    }

    // * Change some cells of one row, then validate the whole preview again
    public async Task<AcademicWorkbookPreviewResponse> UpdateRowAsync(Guid previewId, int userId, string sheetName, int rowNumber, UpdatePreviewRowRequest request)
    {
        AcademicWorkbookPreview preview = GetOwnedPreview(previewId, userId);
        string sheet = FindSheet(sheetName);

        // * Only the sheet's own columns can be edited
        string[] columns = AcademicWorkbookSchema.GetColumns(sheet);
        foreach (string column in request.Values.Keys)
        {
            if (!columns.Contains(column))
            {
                throw new ApiException(StatusCodes.Status400BadRequest, ErrorCodes.ValidationFailed,
                    $"'{column}' is not a column of {sheet}. Columns: {string.Join(", ", columns)}.");
            }
        }

        lock (preview.EditLock)
        {
            RefuseIfPublished(preview);
            PreviewRow row = FindRow(preview, sheet, rowNumber);
            foreach (KeyValuePair<string, string?> change in request.Values)
            {
                string value = (change.Value ?? "").Trim();

                // ! A new password is hashed immediately; an empty value removes it
                if (sheet == AcademicWorkbookSchema.Accounts && change.Key == AcademicWorkbookSchema.PasswordColumn)
                {
                    row.PasswordHash = value.Length == 0 ? null : _passwordVerifier.HashPassword(value);
                    row.PasswordLength = value.Length;
                }
                else
                {
                    row.Values[change.Key] = value;
                }

                // ? A typed value replaces a formula
                row.FormulaColumns.Remove(change.Key);
            }
        }

        _logger.LogInformation("User {UserId} edited {Sheet} row {RowNumber} in preview {PreviewId}", userId, sheet, rowNumber, previewId);
        return await ValidateAsync(preview);
    }

    // * Remove one row from the preview, then validate the whole preview again
    public async Task<AcademicWorkbookPreviewResponse> DeleteRowAsync(Guid previewId, int userId, string sheetName, int rowNumber)
    {
        AcademicWorkbookPreview preview = GetOwnedPreview(previewId, userId);
        string sheet = FindSheet(sheetName);

        lock (preview.EditLock)
        {
            RefuseIfPublished(preview);
            PreviewRow row = FindRow(preview, sheet, rowNumber);
            preview.Sheets[sheet].Remove(row);
        }

        _logger.LogInformation("User {UserId} removed {Sheet} row {RowNumber} from preview {PreviewId}", userId, sheet, rowNumber, previewId);
        return await ValidateAsync(preview);
    }

    public void Discard(Guid previewId, int userId)
    {
        if (!_previewStore.Remove(previewId, userId))
        {
            throw PreviewNotFound();
        }
    }

    private async Task<AcademicWorkbookPreviewResponse> ValidateAsync(AcademicWorkbookPreview preview)
    {
        // ? Copy under the lock so validation sees a consistent set of rows
        Dictionary<string, List<PreviewRow>> rows;
        lock (preview.EditLock)
        {
            rows = preview.CopySheets();
        }

        ExistingAcademicData existing = await ExistingAcademicData.LoadAsync(_db);
        AcademicWorkbookPreviewResponse response = _validator.Validate(preview, rows, existing);

        // ? A published preview shows its result and cannot be published again
        response.PublishResult = preview.PublishResult;
        if (preview.PublishResult != null)
        {
            response.CanPublish = false;
        }

        return response;
    }

    // * Publish the checked preview into the database through dbo.usp_PublishAcademicWorkbook
    // ? The procedure validates again, writes everything in one transaction and rolls back on any error.
    // ? Retries are safe: the same preview returns its first result, and records are matched by natural keys.
    public async Task<PublishResultResponse> PublishAsync(Guid previewId, int userId)
    {
        AcademicWorkbookPreview preview = GetOwnedPreview(previewId, userId);

        // ! One publish of a preview at a time; a double-click waits and then gets the same result
        await preview.PublishLock.WaitAsync();
        try
        {
            if (preview.PublishResult != null)
            {
                return RepeatResult(preview.PublishResult);
            }

            // * Check the rows again against the database as it is now
            Dictionary<string, List<PreviewRow>> rows;
            lock (preview.EditLock)
            {
                rows = preview.CopySheets();
            }

            ExistingAcademicData existing = await ExistingAcademicData.LoadAsync(_db);
            AcademicWorkbookPreviewResponse check = _validator.Validate(preview, rows, existing);
            if (!check.CanPublish)
            {
                string message = $"Fix or remove the {check.Summary.ErrorRows} row(s) with errors before publishing.";
                if (check.WorkbookErrors.Count > 0)
                {
                    message = $"Fix the {check.WorkbookErrors.Count} workbook problem(s) and {check.Summary.ErrorRows} row(s) with errors before publishing.";
                }

                if (check.Summary.TotalRows == 0)
                {
                    message = "The workbook has no rows to publish.";
                }

                throw new ApiException(StatusCodes.Status409Conflict, ErrorCodes.PreviewHasErrors, message, CollectPreviewErrors(check));
            }

            // ! Contains password hashes: never log it
            string payload = _payloadBuilder.BuildJson(rows);
            string payloadSha256 = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(payload)));

            int fileAssetId = await GetOrRegisterRecordFileAsync(preview, rows, userId, payloadSha256);
            PublishResultResponse result = await RunPublishProcedureAsync(userId, fileAssetId, payload);
            result.RoleRequests = await RemoveAlreadyGrantedAsync(result.RoleRequests);
            result.PreviewId = preview.PreviewId;
            result.PublishedAtUtc = DateTime.UtcNow;
            preview.PublishResult = result;

            _logger.LogInformation(
                "User {UserId} published preview {PreviewId} as import {ImportBatchId}: {RecordsAdded} records added, {RoleRequests} role requests",
                userId, previewId, result.ImportBatchId, result.RecordsAdded, result.RoleRequests.Count);
            return result;
        }
        finally
        {
            preview.PublishLock.Release();
        }
    }

    // * Save the password-free record copy and register it, or reuse it when the payload is unchanged
    private async Task<int> GetOrRegisterRecordFileAsync(AcademicWorkbookPreview preview, Dictionary<string, List<PreviewRow>> rows, int userId, string payloadSha256)
    {
        if (preview.LastFileAssetId != null && preview.LastPayloadSha256 == payloadSha256)
        {
            return preview.LastFileAssetId.Value;
        }

        byte[] recordCopy = _payloadBuilder.BuildSanitizedWorkbook(rows);
        string checksum = Convert.ToHexString(SHA256.HashData(recordCopy));
        string storageKey = await _fileStorage.SaveAsync(RecordFolder, ".xlsx", recordCopy);

        int fileAssetId;
        try
        {
            fileAssetId = await RegisterFileAsync(userId, storageKey, preview.FileName, checksum);
        }
        catch
        {
            // ? Do not leave an unregistered file behind
            _fileStorage.Delete(storageKey);
            throw;
        }

        preview.LastFileAssetId = fileAssetId;
        preview.LastPayloadSha256 = payloadSha256;
        return fileAssetId;
    }

    // * dbo.usp_RegisterFile returns the new file_asset_id
    private async Task<int> RegisterFileAsync(int userId, string storageKey, string originalName, string checksum)
    {
        DbConnection connection = _db.Database.GetDbConnection();
        await _db.Database.OpenConnectionAsync();
        try
        {
            using DbCommand command = connection.CreateCommand();
            command.CommandText = "dbo.usp_RegisterFile";
            command.CommandType = CommandType.StoredProcedure;
            command.Parameters.Add(new SqlParameter("@ActorId", SqlDbType.Int) { Value = userId });
            command.Parameters.Add(new SqlParameter("@StorageKey", SqlDbType.NVarChar, 256) { Value = storageKey });
            command.Parameters.Add(new SqlParameter("@OriginalName", SqlDbType.NVarChar, 256) { Value = Truncate(originalName, 256) });
            command.Parameters.Add(new SqlParameter("@MimeType", SqlDbType.NVarChar, 128) { Value = XlsxMimeType });
            command.Parameters.Add(new SqlParameter("@Checksum", SqlDbType.NVarChar, 256) { Value = "sha256:" + checksum });

            object? value = await command.ExecuteScalarAsync();
            return Convert.ToInt32(value);
        }
        finally
        {
            await _db.Database.CloseConnectionAsync();
        }
    }

    // * Call dbo.usp_PublishAcademicWorkbook and read its two result sets
    private async Task<PublishResultResponse> RunPublishProcedureAsync(int userId, int fileAssetId, string payload)
    {
        PublishResultResponse result = new PublishResultResponse();
        result.FileAssetId = fileAssetId;
        SqlException? rejection = null;

        DbConnection connection = _db.Database.GetDbConnection();
        await _db.Database.OpenConnectionAsync();
        try
        {
            using DbCommand command = connection.CreateCommand();
            command.CommandText = "dbo.usp_PublishAcademicWorkbook";
            command.CommandType = CommandType.StoredProcedure;

            // ? A full workbook inserts about 1,600 records; allow plenty of time
            command.CommandTimeout = 300;
            command.Parameters.Add(new SqlParameter("@ActorId", SqlDbType.Int) { Value = userId });
            command.Parameters.Add(new SqlParameter("@FileId", SqlDbType.Int) { Value = fileAssetId });
            command.Parameters.Add(new SqlParameter("@Workbook", SqlDbType.NVarChar, -1) { Value = payload });

            using DbDataReader reader = await command.ExecuteReaderAsync();

            // * Result 1: import_batch_id, records_added
            if (!await reader.ReadAsync())
            {
                throw new InvalidOperationException("The publish procedure returned no import result.");
            }

            result.ImportBatchId = reader.GetInt32(0);
            result.RecordsAdded = reader.GetInt32(1);

            // * Result 2: privileged role requests for the Director (staff_number, role_code, department_code)
            if (await reader.NextResultAsync())
            {
                while (await reader.ReadAsync())
                {
                    RoleRequestResponse request = new RoleRequestResponse();
                    request.StaffNumber = reader.GetString(0);
                    request.RoleCode = reader.GetString(1);
                    request.DepartmentCode = reader.IsDBNull(2) ? null : reader.GetString(2);
                    result.RoleRequests.Add(request);
                }
            }
        }
        catch (SqlException exception) when (exception.Number == SqlWorkbookRejected)
        {
            // ? The procedure rolled back every row and recorded the reasons as a FAILED import
            rejection = exception;
        }
        finally
        {
            await _db.Database.CloseConnectionAsync();
        }

        if (rejection != null)
        {
            Dictionary<string, string[]> errors = await LoadRecordedErrorsAsync(fileAssetId);
            _logger.LogWarning("Publish of file {FileAssetId} was rejected and rolled back ({ErrorCount} recorded problems)", fileAssetId, errors.Count);
            throw new ApiException(StatusCodes.Status409Conflict, ErrorCodes.PublishFailed, rejection.Message, errors);
        }

        return result;
    }

    // * Row problems the procedure saved in IMPORT_ERROR for this file's latest failed import
    private async Task<Dictionary<string, string[]>> LoadRecordedErrorsAsync(int fileAssetId)
    {
        Dictionary<string, string[]> errors = new Dictionary<string, string[]>();

        // ? Latest FAILED batch for this file
        // ORIGINAL LINQ (kept for reference)
        // int? batchId = await _db.ImportBatches.AsNoTracking()
        //     .Where(batch => batch.FileAssetId == fileAssetId && batch.ImportStatus == "FAILED")
        //     .OrderByDescending(batch => batch.ImportBatchId)
        //     .Select(batch => (int?)batch.ImportBatchId)
        //     .FirstOrDefaultAsync();
        List<int> batchRows = await _db.Database
            .SqlQuery<int>($@"
                SELECT TOP (1) import_batch_id AS Value
                FROM dbo.IMPORT_BATCH
                WHERE file_asset_id = {fileAssetId} AND import_status = N'FAILED'
                ORDER BY import_batch_id DESC")
            .ToListAsync();
        int? batchId = batchRows.Count > 0 ? batchRows[0] : null;
        if (batchId == null)
        {
            return errors;
        }

        // ORIGINAL LINQ (kept for reference)
        // var rows = await _db.ImportErrors.AsNoTracking()
        //     .Where(error => error.ImportBatchId == batchId.Value)
        //     .OrderBy(error => error.ImportErrorId)
        //     .Take(MaxReturnedErrors)
        //     .Select(error => new { error.SheetName, error.RowNumber, error.ColumnName, error.ErrorMessage })
        //     .ToListAsync();
        List<RecordedErrorRow> rows = await _db.Database
            .SqlQuery<RecordedErrorRow>($@"
                SELECT TOP ({MaxReturnedErrors})
                    sheet_name AS SheetName,
                    row_number AS RowNumber,
                    column_name AS ColumnName,
                    error_message AS ErrorMessage
                FROM dbo.IMPORT_ERROR
                WHERE import_batch_id = {batchId.Value}
                ORDER BY import_error_id")
            .ToListAsync();

        foreach (RecordedErrorRow row in rows)
        {
            // ? The procedure numbers rows as entries (1 = first data row)
            string key = $"{row.SheetName} entry {row.RowNumber}";
            string message = row.ColumnName == null ? row.ErrorMessage : row.ColumnName + ": " + row.ErrorMessage;
            List<string> messages = new List<string>();
            if (errors.TryGetValue(key, out string[]? earlier))
            {
                messages.AddRange(earlier);
            }

            messages.Add(message);
            errors[key] = messages.ToArray();
        }

        return errors;
    }

    // * Row errors from a preview check, keyed by "Sheet row N"
    private static Dictionary<string, string[]> CollectPreviewErrors(AcademicWorkbookPreviewResponse check)
    {
        Dictionary<string, string[]> errors = new Dictionary<string, string[]>();
        if (check.WorkbookErrors.Count > 0)
        {
            errors["Workbook"] = check.WorkbookErrors.ToArray();
        }

        foreach (PreviewSheetResponse sheet in check.Sheets)
        {
            foreach (PreviewRowResponse row in sheet.Rows)
            {
                if (row.Errors.Count == 0)
                {
                    continue;
                }

                if (errors.Count >= MaxReturnedErrors)
                {
                    return errors;
                }

                List<string> messages = new List<string>();
                foreach (PreviewMessage error in row.Errors)
                {
                    messages.Add(error.Column == null ? error.Message : error.Column + ": " + error.Message);
                }

                errors[$"{sheet.Name} row {row.RowNumber}"] = messages.ToArray();
            }
        }

        return errors;
    }

    // * Keep only role requests the Director still has to grant
    // ? The procedure lists every non-TEACHER row, including roles the account already holds
    private async Task<List<RoleRequestResponse>> RemoveAlreadyGrantedAsync(List<RoleRequestResponse> requests)
    {
        if (requests.Count == 0)
        {
            return requests;
        }

        // ? Active grants as staff number + role + department code (vw_ActiveUserRole)
        // ORIGINAL LINQ (kept for reference)
        // var activeGrants = await (
        //     from grant in _db.VwActiveUserRoles.AsNoTracking()
        //     join user in _db.AppUsers.AsNoTracking() on grant.UserId equals user.UserId
        //     join department in _db.Departments.AsNoTracking() on grant.DepartmentId equals (int?)department.DepartmentId into departments
        //     from department in departments.DefaultIfEmpty()
        //     select new { user.StaffNumber, grant.RoleCode, DepartmentCode = department == null ? "" : department.DepartmentCode }
        // ).ToListAsync();
        List<ActiveGrantRow> activeGrants = await _db.Database
            .SqlQuery<ActiveGrantRow>($@"
                SELECT
                    u.staff_number AS StaffNumber,
                    r.role_code AS RoleCode,
                    ISNULL(d.department_code, N'') AS DepartmentCode
                FROM dbo.vw_ActiveUserRole AS r
                INNER JOIN dbo.APP_USER AS u ON u.user_id = r.user_id
                LEFT JOIN dbo.DEPARTMENT AS d ON d.department_id = r.department_id")
            .ToListAsync();

        HashSet<string> granted = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (ActiveGrantRow grant in activeGrants)
        {
            granted.Add(ExistingAcademicData.Key(grant.StaffNumber, grant.RoleCode, grant.DepartmentCode));
        }

        List<RoleRequestResponse> pending = new List<RoleRequestResponse>();
        foreach (RoleRequestResponse request in requests)
        {
            if (!granted.Contains(ExistingAcademicData.Key(request.StaffNumber, request.RoleCode, request.DepartmentCode)))
            {
                pending.Add(request);
            }
        }

        return pending;
    }

    private static PublishResultResponse RepeatResult(PublishResultResponse first)
    {
        PublishResultResponse repeat = new PublishResultResponse();
        repeat.PreviewId = first.PreviewId;
        repeat.ImportBatchId = first.ImportBatchId;
        repeat.RecordsAdded = first.RecordsAdded;
        repeat.FileAssetId = first.FileAssetId;
        repeat.PublishedAtUtc = first.PublishedAtUtc;
        repeat.RoleRequests = first.RoleRequests;
        repeat.AlreadyPublished = true;
        return repeat;
    }

    private static void RefuseIfPublished(AcademicWorkbookPreview preview)
    {
        if (preview.PublishResult != null)
        {
            throw new ApiException(StatusCodes.Status409Conflict, ErrorCodes.AlreadyPublished,
                "This preview has already been published and can no longer be edited. Upload the workbook again to make further changes.");
        }
    }

    private static string Truncate(string value, int maxLength)
    {
        return value.Length <= maxLength ? value : value.Substring(0, maxLength);
    }

    // ! Another user's preview is reported as not found, so preview IDs reveal nothing
    private AcademicWorkbookPreview GetOwnedPreview(Guid previewId, int userId)
    {
        AcademicWorkbookPreview? preview = _previewStore.Get(previewId, userId);
        if (preview == null)
        {
            throw PreviewNotFound();
        }

        return preview;
    }

    private static string FindSheet(string sheetName)
    {
        string? sheet = AcademicWorkbookSchema.FindSheet(sheetName);
        if (sheet == null)
        {
            throw new ApiException(StatusCodes.Status404NotFound, ErrorCodes.NotFound, $"Sheet '{sheetName}' is not part of the academic workbook.");
        }

        return sheet;
    }

    private static PreviewRow FindRow(AcademicWorkbookPreview preview, string sheet, int rowNumber)
    {
        if (preview.Sheets.TryGetValue(sheet, out List<PreviewRow>? rows))
        {
            foreach (PreviewRow row in rows)
            {
                if (row.RowNumber == rowNumber)
                {
                    return row;
                }
            }
        }

        throw new ApiException(StatusCodes.Status404NotFound, ErrorCodes.NotFound, $"{sheet} has no row {rowNumber} in this preview.");
    }

    private static ApiException PreviewNotFound()
    {
        return new ApiException(StatusCodes.Status404NotFound, ErrorCodes.NotFound, "Preview not found. It may have expired; upload the workbook again.");
    }

    // * One problem the publish procedure recorded
    private class RecordedErrorRow
    {
        public string SheetName { get; set; } = null!;

        public int RowNumber { get; set; }

        public string? ColumnName { get; set; }

        public string ErrorMessage { get; set; } = null!;
    }

    // * A role an account already holds
    private class ActiveGrantRow
    {
        public string StaffNumber { get; set; } = null!;

        public string RoleCode { get; set; } = null!;

        public string DepartmentCode { get; set; } = null!;
    }
}
