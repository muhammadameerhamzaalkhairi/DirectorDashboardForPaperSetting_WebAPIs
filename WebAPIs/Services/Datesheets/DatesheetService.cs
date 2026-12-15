using System.Collections.Concurrent;
using System.Data;
using System.Globalization;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using WebAPIs.Data;
using WebAPIs.Errors;
using WebAPIs.Models.Datesheets;
using WebAPIs.Services.Common;
using WebAPIs.Services.Exams;

namespace WebAPIs.Services.Datesheets;

// * An uploaded datesheet waiting for Confirm & Set Current (kept in memory only)
public class DatesheetPreview
{
    public Guid PreviewId { get; set; }
    public int OwnerUserId { get; set; }
    public string FileName { get; set; } = "";
    public DateTime UploadedAtUtc { get; set; }
    public DateTime ExpiresAtUtc { get; set; }
    public DatesheetReadResult Read { get; set; } = new DatesheetReadResult();

    // ? One confirmation at a time; retries reuse the draft and the first result
    public SemaphoreSlim ConfirmLock { get; } = new SemaphoreSlim(1, 1);
    public int? DraftDatesheetId { get; set; }
    public bool ExamCycleCreated { get; set; }
    public DatesheetConfirmResponse? ConfirmResult { get; set; }
}

// * In-memory store of datesheet previews (singleton)
public class DatesheetPreviewStore
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(120);
    private readonly ConcurrentDictionary<Guid, DatesheetPreview> _previews = new ConcurrentDictionary<Guid, DatesheetPreview>();

    public void Add(DatesheetPreview preview)
    {
        DateTime now = DateTime.UtcNow;
        foreach (KeyValuePair<Guid, DatesheetPreview> entry in _previews)
        {
            if (entry.Value.ExpiresAtUtc < now)
            {
                _previews.TryRemove(entry.Key, out _);
            }
        }

        preview.ExpiresAtUtc = now.Add(Lifetime);
        _previews[preview.PreviewId] = preview;
    }

    // ! Another user's preview is treated as missing
    public DatesheetPreview? Get(Guid previewId, int userId)
    {
        if (!_previews.TryGetValue(previewId, out DatesheetPreview? preview) || preview.ExpiresAtUtc < DateTime.UtcNow || preview.OwnerUserId != userId)
        {
            return null;
        }

        preview.ExpiresAtUtc = DateTime.UtcNow.Add(Lifetime);
        return preview;
    }
}

// * Data Cell's datesheet upload: preview the detected exam, then Confirm & Set Current
// ? Preview never writes to the database. Only confirmation changes the current exam for all roles.
public class DatesheetService
{
    public const long MaxFileBytes = 5 * 1024 * 1024;

    // ! Project rule: the default submission deadline is two calendar days before the first exam starts
    private const int DeadlineDaysBeforeFirstExam = 2;

    private readonly BiitDbContext _db;
    private readonly DatesheetPreviewStore _previewStore;
    private readonly DatesheetReader _reader;
    private readonly AppTimeZone _timeZone;
    private readonly CurrentExamService _currentExamService;
    private readonly ILogger<DatesheetService> _logger;

    public DatesheetService(BiitDbContext db, DatesheetPreviewStore previewStore, DatesheetReader reader, AppTimeZone timeZone,
        CurrentExamService currentExamService, ILogger<DatesheetService> logger)
    {
        _db = db;
        _previewStore = previewStore;
        _reader = reader;
        _timeZone = timeZone;
        _currentExamService = currentExamService;
        _logger = logger;
    }

    public async Task<DatesheetPreviewResponse> UploadAsync(int userId, IFormFile? file)
    {
        // * Validate the upload before reading it
        if (file == null || file.Length == 0)
        {
            throw new ApiException(StatusCodes.Status400BadRequest, ErrorCodes.ValidationFailed, "Choose the datesheet workbook (.xlsx) to upload.");
        }

        if (file.Length > MaxFileBytes)
        {
            throw new ApiException(StatusCodes.Status400BadRequest, ErrorCodes.ValidationFailed, "The datesheet is larger than 5 MB.");
        }

        string fileName = Path.GetFileName(file.FileName);
        if (!string.Equals(Path.GetExtension(fileName), ".xlsx", StringComparison.OrdinalIgnoreCase))
        {
            throw new ApiException(StatusCodes.Status400BadRequest, ErrorCodes.ValidationFailed, "Upload the datesheet as an Excel .xlsx workbook.");
        }

        DatesheetPreview preview = new DatesheetPreview();
        preview.PreviewId = Guid.NewGuid();
        preview.OwnerUserId = userId;
        preview.FileName = fileName;
        preview.UploadedAtUtc = DateTime.UtcNow;

        // ? Read in memory only; the datesheet file is not stored
        using MemoryStream buffer = new MemoryStream();
        await file.CopyToAsync(buffer);
        buffer.Position = 0;
        try
        {
            preview.Read = _reader.Read(buffer);
        }
        catch (Exception exception)
        {
            _logger.LogWarning("Uploaded datesheet could not be read as an .xlsx workbook ({ExceptionType})", exception.GetType().Name);
            throw new ApiException(StatusCodes.Status400BadRequest, ErrorCodes.ValidationFailed, "The file could not be read as an Excel .xlsx workbook.");
        }

        _previewStore.Add(preview);
        DatesheetPreviewResponse response = await BuildPreviewAsync(preview);
        _logger.LogInformation("User {UserId} previewed datesheet {PreviewId}: {Session} {ExamType}, first exam {FirstExamDate}, {Errors} errors",
            userId, preview.PreviewId, response.SessionName, response.ExamType, response.FirstExamDate, response.Errors.Count);
        return response;
    }

    public async Task<DatesheetPreviewResponse> GetAsync(Guid previewId, int userId)
    {
        DatesheetPreview preview = GetOwnedPreview(previewId, userId);
        return await BuildPreviewAsync(preview);
    }

    // * Confirm & Set Current: save the draft and publish it, which makes this exam current for all roles
    public async Task<DatesheetConfirmResponse> ConfirmAsync(Guid previewId, int userId)
    {
        DatesheetPreview preview = GetOwnedPreview(previewId, userId);

        // ! One confirmation of a preview at a time; a repeat returns the first result
        await preview.ConfirmLock.WaitAsync();
        try
        {
            if (preview.ConfirmResult != null)
            {
                return RepeatResult(preview.ConfirmResult);
            }

            // * Check again against the database as it is now
            DatesheetPreviewResponse check = await BuildPreviewAsync(preview);
            if (!check.CanConfirm)
            {
                Dictionary<string, string[]> errors = new Dictionary<string, string[]> { ["Datesheet"] = check.Errors.ToArray() };
                throw new ApiException(StatusCodes.Status409Conflict, ErrorCodes.PreviewHasErrors, "Correct the datesheet before confirming it.", errors);
            }

            // * Create the exam cycle when the session exists but this exam type has no cycle yet
            int examCycleId;
            if (check.ExamCycleId != null)
            {
                examCycleId = check.ExamCycleId.Value;
            }
            else
            {
                examCycleId = await StoredProcedure.ExecuteForIdAsync(_db, "dbo.usp_AddExamCycle",
                    new SqlParameter("@ActorId", SqlDbType.Int) { Value = userId },
                    new SqlParameter("@session_id", SqlDbType.Int) { Value = check.SessionId!.Value },
                    new SqlParameter("@exam_type", SqlDbType.NVarChar, 40) { Value = check.ExamType! });
                preview.ExamCycleCreated = true;
            }

            // * Save the draft once; a retry after a failed publish reuses it instead of adding a revision
            if (preview.DraftDatesheetId == null)
            {
                DateOnly firstExamDate = preview.Read.FirstExamDate!.Value;
                preview.DraftDatesheetId = await StoredProcedure.ExecuteForIdAsync(_db, "dbo.usp_SaveDatesheetSessionDraft",
                    new SqlParameter("@ActorId", SqlDbType.Int) { Value = userId },
                    new SqlParameter("@ExamCycleId", SqlDbType.Int) { Value = examCycleId },
                    new SqlParameter("@FirstExamDate", SqlDbType.Date) { Value = firstExamDate.ToDateTime(TimeOnly.MinValue) },
                    new SqlParameter("@SubmissionDueAt", SqlDbType.DateTime2) { Value = check.SubmissionDueAtUtc!.Value },
                    new SqlParameter("@ImportBatchId", SqlDbType.Int) { Value = DBNull.Value });
            }

            // * Publish: supersedes the previous published revision and sets the current exam
            await StoredProcedure.ExecuteForIdAsync(_db, "dbo.usp_PublishDatesheet",
                new SqlParameter("@ActorId", SqlDbType.Int) { Value = userId },
                new SqlParameter("@DatesheetId", SqlDbType.Int) { Value = preview.DraftDatesheetId.Value });

            DatesheetConfirmResponse result = new DatesheetConfirmResponse();
            result.PreviewId = preview.PreviewId;
            result.DatesheetId = preview.DraftDatesheetId.Value;
            // ORIGINAL LINQ (kept for reference)
            // result.RevisionNumber = await _db.Datesheets.AsNoTracking()
            //     .Where(datesheet => datesheet.DatesheetId == result.DatesheetId)
            //     .Select(datesheet => datesheet.RevisionNumber)
            //     .FirstAsync();
            List<int> revisionRows = await _db.Database
                .SqlQuery<int>($@"SELECT TOP (1) revision_number AS Value FROM dbo.DATESHEET WHERE datesheet_id = {result.DatesheetId}")
                .ToListAsync();
            result.RevisionNumber = revisionRows.First();
            result.ExamCycleId = examCycleId;
            result.ExamCycleCreated = preview.ExamCycleCreated;
            result.ConfirmedAtUtc = DateTime.UtcNow;
            result.CurrentExam = await _currentExamService.GetCurrentExamAsync();
            preview.ConfirmResult = result;

            _logger.LogInformation("User {UserId} confirmed datesheet {DatesheetId} (revision {Revision}) and set exam cycle {ExamCycleId} as current",
                userId, result.DatesheetId, result.RevisionNumber, examCycleId);
            return result;
        }
        finally
        {
            preview.ConfirmLock.Release();
        }
    }

    // * Combine what was read from the file with read-only checks against the database
    private async Task<DatesheetPreviewResponse> BuildPreviewAsync(DatesheetPreview preview)
    {
        DatesheetReadResult read = preview.Read;
        DatesheetPreviewResponse response = new DatesheetPreviewResponse();
        response.PreviewId = preview.PreviewId;
        response.FileName = preview.FileName;
        response.UploadedAtUtc = preview.UploadedAtUtc;
        response.ExpiresAtUtc = preview.ExpiresAtUtc;
        response.FirstWorksheet = read.FirstWorksheet;
        response.HeadingText = read.HeadingText;
        response.SessionName = read.SessionName;
        response.ExamType = read.ExamType;
        response.TimeZone = _timeZone.Id;
        response.Errors.AddRange(read.Errors);
        response.Warnings.AddRange(read.Warnings);
        response.CurrentExam = await _currentExamService.GetCurrentExamAsync();
        response.ConfirmResult = preview.ConfirmResult;

        if (read.FirstExamDate != null)
        {
            DateOnly firstExamDate = read.FirstExamDate.Value;
            TimeOnly startTime = read.FirstExamStartTime ?? TimeOnly.MinValue;
            response.FirstExamDate = firstExamDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            response.FirstExamDay = firstExamDate.DayOfWeek.ToString();
            response.FirstExamStartTime = startTime.ToString("HH:mm", CultureInfo.InvariantCulture);

            // ! Deadline = first exam start (Pakistan time) minus two calendar days, stored as UTC
            DateTime deadlineLocal = firstExamDate.ToDateTime(startTime).AddDays(-DeadlineDaysBeforeFirstExam);
            response.SubmissionDueAtLocal = deadlineLocal.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
            response.SubmissionDueAtUtc = DateTime.SpecifyKind(_timeZone.ToUtc(deadlineLocal), DateTimeKind.Utc);

            if (response.SubmissionDueAtUtc < DateTime.UtcNow)
            {
                response.Warnings.Add($"The submission deadline ({response.SubmissionDueAtLocal} Pakistan time) has already passed.");
            }
        }

        await CheckSessionAndCycleAsync(read, response);
        response.CanConfirm = response.Errors.Count == 0 && preview.ConfirmResult == null;
        return response;
    }

    // * The session must already exist (from the academic workbook); the exam cycle may be created on confirm
    private async Task CheckSessionAndCycleAsync(DatesheetReadResult read, DatesheetPreviewResponse response)
    {
        if (read.SessionName == null || read.ExamType == null)
        {
            return;
        }

        // ORIGINAL LINQ (kept for reference)
        // var session = await _db.AcademicSessions.AsNoTracking()
        //     .Where(s => s.SessionName == read.SessionName)
        //     .Select(s => new { s.SessionId, s.StartsOn, s.EndsOn })
        //     .FirstOrDefaultAsync();
        List<DatesheetSessionRow> sessionRows = await _db.Database
            .SqlQuery<DatesheetSessionRow>($@"
                SELECT TOP (1) session_id AS SessionId, starts_on AS StartsOn, ends_on AS EndsOn
                FROM dbo.ACADEMIC_SESSION
                WHERE session_name = {read.SessionName}")
            .ToListAsync();
        DatesheetSessionRow? session = sessionRows.Count > 0 ? sessionRows[0] : null;
        if (session == null)
        {
            response.Errors.Add($"Session '{read.SessionName}' does not exist. Publish the academic workbook for this session first.");
            return;
        }

        response.SessionId = session.SessionId;

        // ? Same rule as dbo.usp_SaveDatesheetSessionDraft
        if (read.FirstExamDate != null && (read.FirstExamDate < session.StartsOn || read.FirstExamDate > session.EndsOn))
        {
            response.Errors.Add($"The first exam date {read.FirstExamDate:dd-MM-yyyy} is outside {read.SessionName} ({session.StartsOn:dd-MM-yyyy} to {session.EndsOn:dd-MM-yyyy}).");
        }

        string examType = read.ExamType;
        // ORIGINAL LINQ (kept for reference)
        // response.ExamCycleId = await _db.ExamCycles.AsNoTracking()
        //     .Where(cycle => cycle.SessionId == session.SessionId && cycle.ExamType == examType)
        //     .Select(cycle => (int?)cycle.ExamCycleId)
        //     .FirstOrDefaultAsync();
        List<int> cycleRows = await _db.Database
            .SqlQuery<int>($@"
                SELECT TOP (1) exam_cycle_id AS Value
                FROM dbo.EXAM_CYCLE
                WHERE session_id = {session.SessionId} AND exam_type = {examType}")
            .ToListAsync();
        response.ExamCycleId = cycleRows.Count > 0 ? cycleRows[0] : null;
        if (response.ExamCycleId == null)
        {
            response.Warnings.Add($"{read.SessionName} has no {examType} exam cycle yet. Confirm & Set Current will create it.");
        }

        // ? Confirming the exam that is already current adds a new revision and supersedes the old one
        if (response.CurrentExam.IsSet && response.CurrentExam.ExamCycleId == response.ExamCycleId && response.ExamCycleId != null)
        {
            response.Warnings.Add($"{read.SessionName} {examType} is already the current exam (revision {response.CurrentExam.RevisionNumber}). Confirming replaces it with a new revision.");
        }
    }

    private DatesheetPreview GetOwnedPreview(Guid previewId, int userId)
    {
        DatesheetPreview? preview = _previewStore.Get(previewId, userId);
        if (preview == null)
        {
            throw new ApiException(StatusCodes.Status404NotFound, ErrorCodes.NotFound, "Datesheet preview not found. It may have expired; upload the datesheet again.");
        }

        return preview;
    }

    private static DatesheetConfirmResponse RepeatResult(DatesheetConfirmResponse first)
    {
        DatesheetConfirmResponse repeat = new DatesheetConfirmResponse();
        repeat.PreviewId = first.PreviewId;
        repeat.DatesheetId = first.DatesheetId;
        repeat.RevisionNumber = first.RevisionNumber;
        repeat.ExamCycleId = first.ExamCycleId;
        repeat.ExamCycleCreated = first.ExamCycleCreated;
        repeat.ConfirmedAtUtc = first.ConfirmedAtUtc;
        repeat.CurrentExam = first.CurrentExam;
        repeat.AlreadyConfirmed = true;
        return repeat;
    }

    // * The session named in the datesheet heading
    private class DatesheetSessionRow
    {
        public int SessionId { get; set; }

        public DateOnly StartsOn { get; set; }

        public DateOnly EndsOn { get; set; }
    }
}
