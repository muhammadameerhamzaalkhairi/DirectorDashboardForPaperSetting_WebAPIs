using System.Collections.Concurrent;
using WebAPIs.Models.AcademicImport;

namespace WebAPIs.Services.AcademicImport;

// * One workbook row held in a preview
public class PreviewRow
{
    // ? The Excel row number, so Data Cell can find the row in the original file
    public int RowNumber { get; set; }

    // ? Cell text by column name (password excluded)
    public Dictionary<string, string> Values { get; set; } = new Dictionary<string, string>(StringComparer.Ordinal);

    // ? Cells that contained a formula; formulas are rejected
    public List<string> FormulaColumns { get; set; } = new List<string>();

    // ! Accounts only: PasswordHasher hash of the initial password. Never returned or logged.
    public string? PasswordHash { get; set; }

    // ? Length of the typed password, kept so the length rule can be checked after hashing
    public int PasswordLength { get; set; }

    public PreviewRow Copy()
    {
        PreviewRow copy = new PreviewRow();
        copy.RowNumber = RowNumber;
        copy.Values = new Dictionary<string, string>(Values, StringComparer.Ordinal);
        copy.FormulaColumns = new List<string>(FormulaColumns);
        copy.PasswordHash = PasswordHash;
        copy.PasswordLength = PasswordLength;
        return copy;
    }
}

// * An uploaded workbook waiting for Data Cell to review, edit and publish
// ? Kept only in memory: preview never writes to the database or to disk.
public class AcademicWorkbookPreview
{
    public Guid PreviewId { get; set; }

    public int OwnerUserId { get; set; }

    public string FileName { get; set; } = "";

    public long FileSizeBytes { get; set; }

    // ? SHA-256 of the uploaded bytes, used later to recognise a re-upload of the same file
    public string FileSha256 { get; set; } = "";

    public DateTime UploadedAtUtc { get; set; }

    public DateTime ExpiresAtUtc { get; set; }

    // ? Problems with the workbook as a whole (unknown sheet, wrong headers)
    public List<string> WorkbookErrors { get; set; } = new List<string>();

    // ? Sheets that were present in the uploaded file
    public HashSet<string> SheetsInFile { get; set; } = new HashSet<string>(StringComparer.Ordinal);

    public Dictionary<string, List<PreviewRow>> Sheets { get; set; } = new Dictionary<string, List<PreviewRow>>(StringComparer.Ordinal);

    // ? Edits lock this object so two requests cannot change the same preview at once
    public object EditLock { get; } = new object();

    // ? Only one publish of this preview runs at a time; a second request waits and reuses the result
    public SemaphoreSlim PublishLock { get; } = new SemaphoreSlim(1, 1);

    // ? Set after a successful publish; later publish requests return it and edits are refused
    public PublishResultResponse? PublishResult { get; set; }

    // ? The file registered for the last publish attempt and the payload it recorded.
    // ? A retry with the same payload reuses the file, so the procedure recognises the retry.
    public int? LastFileAssetId { get; set; }

    public string? LastPayloadSha256 { get; set; }

    // * Copy the rows so validation can run without holding the edit lock
    public Dictionary<string, List<PreviewRow>> CopySheets()
    {
        Dictionary<string, List<PreviewRow>> copy = new Dictionary<string, List<PreviewRow>>(StringComparer.Ordinal);
        foreach (KeyValuePair<string, List<PreviewRow>> sheet in Sheets)
        {
            List<PreviewRow> rows = new List<PreviewRow>();
            foreach (PreviewRow row in sheet.Value)
            {
                rows.Add(row.Copy());
            }

            copy[sheet.Key] = rows;
        }

        return copy;
    }
}

// * In-memory store of workbook previews (singleton)
// ? Previews expire after a configured time and disappear when the API restarts.
public class AcademicPreviewStore
{
    private readonly ConcurrentDictionary<Guid, AcademicWorkbookPreview> _previews = new ConcurrentDictionary<Guid, AcademicWorkbookPreview>();
    private readonly TimeSpan _lifetime;

    public AcademicPreviewStore(IConfiguration configuration)
    {
        int minutes = configuration.GetValue<int>("AcademicImport:PreviewLifetimeMinutes", 120);
        if (minutes <= 0)
        {
            minutes = 120;
        }

        _lifetime = TimeSpan.FromMinutes(minutes);
    }

    public void Add(AcademicWorkbookPreview preview)
    {
        RemoveExpired();
        preview.ExpiresAtUtc = DateTime.UtcNow.Add(_lifetime);
        _previews[preview.PreviewId] = preview;
    }

    // ! Returns null unless the preview exists, has not expired and belongs to this user
    public AcademicWorkbookPreview? Get(Guid previewId, int userId)
    {
        if (!_previews.TryGetValue(previewId, out AcademicWorkbookPreview? preview))
        {
            return null;
        }

        if (preview.ExpiresAtUtc < DateTime.UtcNow)
        {
            _previews.TryRemove(previewId, out _);
            return null;
        }

        if (preview.OwnerUserId != userId)
        {
            return null;
        }

        // ? Activity keeps the preview alive
        preview.ExpiresAtUtc = DateTime.UtcNow.Add(_lifetime);
        return preview;
    }

    public bool Remove(Guid previewId, int userId)
    {
        AcademicWorkbookPreview? preview = Get(previewId, userId);
        if (preview == null)
        {
            return false;
        }

        return _previews.TryRemove(previewId, out _);
    }

    private void RemoveExpired()
    {
        DateTime now = DateTime.UtcNow;
        foreach (KeyValuePair<Guid, AcademicWorkbookPreview> entry in _previews)
        {
            if (entry.Value.ExpiresAtUtc < now)
            {
                _previews.TryRemove(entry.Key, out _);
            }
        }
    }
}
