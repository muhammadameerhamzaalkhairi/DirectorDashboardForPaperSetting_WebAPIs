using System.Globalization;
using System.Text;
using System.Text.Json;
using ClosedXML.Excel;
using WebAPIs.Services.Common;
using S = WebAPIs.Services.AcademicImport.AcademicWorkbookSchema;

namespace WebAPIs.Services.AcademicImport;

// * Builds what is published from a checked preview:
// *   1. the JSON payload for dbo.usp_PublishAcademicWorkbook, and
// *   2. a password-free .xlsx copy kept in file storage as the record of what was published.
public class AcademicPublishPayloadBuilder
{
    // ? Columns holding a local (Pakistan) date-time that the database stores as UTC
    private static readonly HashSet<string> LocalDateTimeColumns = new HashSet<string> { "starts_at", "valid_from" };

    // ? The procedure reads the Accounts hash from this JSON property
    private const string PasswordHashProperty = "password_hash";

    private readonly AppTimeZone _timeZone;

    public AcademicPublishPayloadBuilder(AppTimeZone timeZone)
    {
        _timeZone = timeZone;
    }

    // * JSON object with one array per sheet, using the sheet and column names as keys
    // ! Contains password hashes: pass it only to the procedure, never log or return it
    public string BuildJson(Dictionary<string, List<PreviewRow>> sheets)
    {
        using MemoryStream stream = new MemoryStream();
        using (Utf8JsonWriter writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            foreach (string sheetName in S.SheetOrder)
            {
                writer.WriteStartArray(sheetName);
                List<PreviewRow> rows = sheets.TryGetValue(sheetName, out List<PreviewRow>? found) ? found : new List<PreviewRow>();
                foreach (PreviewRow row in rows)
                {
                    WriteRow(writer, sheetName, row);
                }

                writer.WriteEndArray();
            }

            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private void WriteRow(Utf8JsonWriter writer, string sheetName, PreviewRow row)
    {
        writer.WriteStartObject();
        foreach (string column in S.GetVisibleColumns(sheetName))
        {
            string value = row.Values.TryGetValue(column, out string? text) ? text.Trim() : "";

            // ? Blank cells become null so the procedure's defaults (COALESCE / NULLIF) apply
            if (value.Length == 0)
            {
                writer.WriteNull(column);
                continue;
            }

            if (LocalDateTimeColumns.Contains(column))
            {
                writer.WriteString(column, ToUtcText(value));
                continue;
            }

            writer.WriteString(column, value);
        }

        // ! Only the hash is sent; the typed password was discarded when it was hashed
        if (sheetName == S.Accounts)
        {
            if (row.PasswordHash != null)
            {
                writer.WriteString(PasswordHashProperty, row.PasswordHash);
            }
            else
            {
                writer.WriteNull(PasswordHashProperty);
            }
        }

        writer.WriteEndObject();
    }

    // * yyyy-MM-dd[ HH:mm[:ss]] in Pakistan time -> yyyy-MM-ddTHH:mm:ss in UTC
    private string ToUtcText(string localText)
    {
        string[] formats = { "yyyy-MM-dd", "yyyy-MM-dd HH:mm", "yyyy-MM-dd HH:mm:ss" };
        DateTime local = DateTime.ParseExact(localText, formats, CultureInfo.InvariantCulture, DateTimeStyles.None);
        DateTime utc = _timeZone.ToUtc(local);
        return utc.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture);
    }

    // * Password-free workbook of exactly the rows being published (after Data Cell's edits)
    public byte[] BuildSanitizedWorkbook(Dictionary<string, List<PreviewRow>> sheets)
    {
        using XLWorkbook workbook = new XLWorkbook();

        IXLWorksheet note = workbook.AddWorksheet(S.InstructionSheet);
        note.Cell(1, 1).Value = "Published academic workbook (record copy). Initial passwords were removed; only their hashes were stored in the database.";

        foreach (string sheetName in S.SheetOrder)
        {
            IXLWorksheet worksheet = workbook.AddWorksheet(sheetName);
            List<string> columns = S.GetVisibleColumns(sheetName);
            for (int index = 0; index < columns.Count; index++)
            {
                worksheet.Cell(1, index + 1).Value = columns[index];
            }

            List<PreviewRow> rows = sheets.TryGetValue(sheetName, out List<PreviewRow>? found) ? found : new List<PreviewRow>();
            int excelRow = 2;
            foreach (PreviewRow row in rows)
            {
                for (int index = 0; index < columns.Count; index++)
                {
                    string value = row.Values.TryGetValue(columns[index], out string? text) ? text : "";

                    // ? Stored as text so codes such as "001" keep their exact form
                    worksheet.Cell(excelRow, index + 1).SetValue(value);
                }

                excelRow++;
            }
        }

        using MemoryStream stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }
}
