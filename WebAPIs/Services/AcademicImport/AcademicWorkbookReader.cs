using System.Globalization;
using ClosedXML.Excel;
using WebAPIs.Services.Auth;

namespace WebAPIs.Services.AcademicImport;

// * Reads an uploaded .xlsx into preview rows
// ! Passwords are hashed as soon as they are read; the plain text is never stored, returned or logged.
public class AcademicWorkbookReader
{
    // ? A generous limit; the real workbook's largest sheet has about 420 rows
    private const int MaxRowsPerSheet = 5000;

    private readonly PasswordVerifier _passwordVerifier;

    public AcademicWorkbookReader(PasswordVerifier passwordVerifier)
    {
        _passwordVerifier = passwordVerifier;
    }

    // ? A typed password waiting to be hashed; exists only inside Read
    private class PendingPassword
    {
        public PreviewRow Row { get; set; } = new PreviewRow();
        public string PlainText { get; set; } = "";
    }

    // * Fill the preview's sheets and workbook-level errors from the workbook stream
    public void Read(Stream workbookStream, AcademicWorkbookPreview preview)
    {
        List<PendingPassword> pendingPasswords = new List<PendingPassword>();
        try
        {
            ReadWorksheets(workbookStream, preview, pendingPasswords);

            // ? Each hash is deliberately slow (PBKDF2), so hash them in parallel
            Parallel.ForEach(pendingPasswords, pending =>
            {
                pending.Row.PasswordHash = _passwordVerifier.HashPassword(pending.PlainText);
                pending.Row.PasswordLength = pending.PlainText.Length;
            });
        }
        finally
        {
            // ! Drop the plain text as soon as hashing is finished or has failed
            foreach (PendingPassword pending in pendingPasswords)
            {
                pending.PlainText = "";
            }

            pendingPasswords.Clear();
        }
    }

    private void ReadWorksheets(Stream workbookStream, AcademicWorkbookPreview preview, List<PendingPassword> pendingPasswords)
    {
        using XLWorkbook workbook = new XLWorkbook(workbookStream);

        foreach (IXLWorksheet worksheet in workbook.Worksheets)
        {
            string sheetName = worksheet.Name.Trim();

            // ? The instruction sheet is for people and is skipped
            if (string.Equals(sheetName, AcademicWorkbookSchema.InstructionSheet, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            string? schemaSheet = AcademicWorkbookSchema.FindSheet(sheetName);
            if (schemaSheet == null)
            {
                preview.WorkbookErrors.Add($"Sheet '{sheetName}' is not part of the academic workbook. Remove it or use the template's sheet names.");
                continue;
            }

            if (schemaSheet != sheetName)
            {
                preview.WorkbookErrors.Add($"Sheet '{sheetName}' must be named exactly '{schemaSheet}'.");
                continue;
            }

            ReadSheet(worksheet, schemaSheet, preview, pendingPasswords);
        }
    }

    private void ReadSheet(IXLWorksheet worksheet, string sheetName, AcademicWorkbookPreview preview, List<PendingPassword> pendingPasswords)
    {
        preview.SheetsInFile.Add(sheetName);
        List<PreviewRow> rows = new List<PreviewRow>();
        preview.Sheets[sheetName] = rows;

        IXLRange? usedRange = worksheet.RangeUsed();
        if (usedRange == null)
        {
            return;
        }

        // * Row 1 is the header: map each expected column to its Excel column number
        int lastColumn = usedRange.LastColumn().ColumnNumber();
        Dictionary<string, int> columnNumbers = new Dictionary<string, int>(StringComparer.Ordinal);
        bool headerOk = true;
        for (int columnNumber = 1; columnNumber <= lastColumn; columnNumber++)
        {
            string header = worksheet.Cell(1, columnNumber).GetFormattedString().Trim();
            if (header.Length == 0)
            {
                continue;
            }

            if (!AcademicWorkbookSchema.GetColumns(sheetName).Contains(header))
            {
                preview.WorkbookErrors.Add($"{sheetName}: unknown column '{header}' in row 1.");
                headerOk = false;
                continue;
            }

            if (columnNumbers.ContainsKey(header))
            {
                preview.WorkbookErrors.Add($"{sheetName}: column '{header}' appears more than once in row 1.");
                headerOk = false;
                continue;
            }

            columnNumbers[header] = columnNumber;
        }

        foreach (string expected in AcademicWorkbookSchema.GetColumns(sheetName))
        {
            if (!columnNumbers.ContainsKey(expected))
            {
                preview.WorkbookErrors.Add($"{sheetName}: column '{expected}' is missing from row 1.");
                headerOk = false;
            }
        }

        // ! Rows cannot be matched to columns reliably when the header is wrong
        if (!headerOk)
        {
            return;
        }

        int lastRow = usedRange.LastRow().RowNumber();
        for (int rowNumber = 2; rowNumber <= lastRow; rowNumber++)
        {
            PreviewRow row = ReadRow(worksheet, sheetName, rowNumber, columnNumbers, pendingPasswords);
            if (IsBlank(row))
            {
                continue;
            }

            if (rows.Count >= MaxRowsPerSheet)
            {
                preview.WorkbookErrors.Add($"{sheetName}: more than {MaxRowsPerSheet} rows. Split the import into smaller workbooks.");
                return;
            }

            rows.Add(row);
        }
    }

    private static PreviewRow ReadRow(IXLWorksheet worksheet, string sheetName, int rowNumber, Dictionary<string, int> columnNumbers, List<PendingPassword> pendingPasswords)
    {
        PreviewRow row = new PreviewRow();
        row.RowNumber = rowNumber;

        foreach (KeyValuePair<string, int> column in columnNumbers)
        {
            IXLCell cell = worksheet.Cell(rowNumber, column.Value);
            if (cell.HasFormula)
            {
                row.FormulaColumns.Add(column.Key);
            }

            // ? For a formula cell this is the last calculated value, shown so Data Cell can retype it
            string text = CellToText(cell.CachedValue);

            // ! The password is queued for hashing and never stored in the row's values
            if (sheetName == AcademicWorkbookSchema.Accounts && column.Key == AcademicWorkbookSchema.PasswordColumn)
            {
                if (text.Length > 0)
                {
                    pendingPasswords.Add(new PendingPassword { Row = row, PlainText = text });
                    row.PasswordLength = text.Length;
                }

                continue;
            }

            row.Values[column.Key] = text;
        }

        return row;
    }

    private static bool IsBlank(PreviewRow row)
    {
        if (row.PasswordLength > 0 || row.FormulaColumns.Count > 0)
        {
            return false;
        }

        foreach (string value in row.Values.Values)
        {
            if (value.Length > 0)
            {
                return false;
            }
        }

        return true;
    }

    // * Convert a cell value to the plain text the validator expects
    // ? Dates become yyyy-MM-dd (or yyyy-MM-dd HH:mm with a time), whole numbers lose their decimals.
    private static string CellToText(XLCellValue value)
    {
        if (value.IsBlank)
        {
            return "";
        }

        if (value.IsText)
        {
            return value.GetText().Trim();
        }

        if (value.IsNumber)
        {
            double number = value.GetNumber();
            if (number == Math.Floor(number) && Math.Abs(number) < 1e15)
            {
                return ((long)number).ToString(CultureInfo.InvariantCulture);
            }

            return number.ToString("0.##########", CultureInfo.InvariantCulture);
        }

        if (value.IsDateTime)
        {
            DateTime date = value.GetDateTime();
            if (date.TimeOfDay == TimeSpan.Zero)
            {
                return date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            }

            return date.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
        }

        if (value.IsBoolean)
        {
            return value.GetBoolean() ? "1" : "0";
        }

        if (value.IsTimeSpan)
        {
            return value.GetTimeSpan().ToString();
        }

        // ? Excel error values such as #N/A
        return value.ToString().Trim();
    }
}
