using System.Globalization;
using System.Text.RegularExpressions;
using ClosedXML.Excel;

namespace WebAPIs.Services.Datesheets;

// * Values read from the first worksheet of a datesheet workbook
public class DatesheetReadResult
{
    public string FirstWorksheet { get; set; } = "";
    public string HeadingText { get; set; } = "";
    public string? SessionName { get; set; }
    public string? ExamType { get; set; }
    public DateOnly? FirstExamDate { get; set; }
    public TimeOnly? FirstExamStartTime { get; set; }
    public List<string> Errors { get; } = new List<string>();
    public List<string> Warnings { get; } = new List<string>();
}

// * Reads session, exam type and first exam date from a datesheet workbook
// ? Rules (first worksheet only):
// ?   row 2  "Mid Exam Date Fall Semester (2026)" -> session "Fall 2026", exam type "Mid"
// ?   B6     "26-10-2026"                          -> first exam date
// ?   A3     "Time: 9:00 AM - 10:30 AM"            -> start time used for the deadline
// ! Timetable rows are not imported; clash management is outside this application's scope.
public class DatesheetReader
{
    private const int HeadingRow = 2;
    private const string StartTimeCell = "A3";
    private const string FirstDayCell = "A6";
    private const string FirstDateCell = "B6";
    private const int FirstDateRow = 6;
    private const int DateColumn = 2;

    private static readonly Regex HeadingPattern = new Regex(
        @"\b(?<exam>mid[\s-]*terms?|mids?|finals?)\b.*?\b(?<season>fall|spring|summer)\b.*?\b(?<year>20\d{2})\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly Regex TimePattern = new Regex(
        @"\b(?<hour>\d{1,2})(:(?<minute>\d{2}))?\s*(?<half>AM|PM)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly string[] DateFormats = { "dd-MM-yyyy", "d-M-yyyy", "dd/MM/yyyy", "d/M/yyyy", "yyyy-MM-dd", "dd.MM.yyyy" };

    public DatesheetReadResult Read(Stream workbookStream)
    {
        DatesheetReadResult result = new DatesheetReadResult();
        using XLWorkbook workbook = new XLWorkbook(workbookStream);

        // ? "First worksheet" means the first tab in the workbook
        IXLWorksheet? worksheet = workbook.Worksheets.OrderBy(sheet => sheet.Position).FirstOrDefault();
        if (worksheet == null)
        {
            result.Errors.Add("The workbook has no worksheets.");
            return result;
        }

        result.FirstWorksheet = worksheet.Name;
        ReadHeading(worksheet, result);
        ReadFirstExamDate(worksheet, result);
        ReadStartTime(worksheet, result);
        return result;
    }

    // * Row 2: session and exam type
    private static void ReadHeading(IXLWorksheet worksheet, DatesheetReadResult result)
    {
        // ? The heading is usually merged across the row, so take the first non-empty cell
        string heading = "";
        foreach (IXLCell cell in worksheet.Row(HeadingRow).CellsUsed())
        {
            string text = cell.GetFormattedString().Trim();
            if (text.Length > 0)
            {
                heading = text;
                break;
            }
        }

        result.HeadingText = heading;
        if (heading.Length == 0)
        {
            result.Errors.Add("Row 2 of the first worksheet is empty. It must name the exam and session, for example 'Mid Exam Date Fall Semester (2026)'.");
            return;
        }

        Match match = HeadingPattern.Match(heading);
        if (!match.Success)
        {
            result.Errors.Add($"Row 2 ('{heading}') does not name an exam type (Mid or Final), a season (Fall, Spring or Summer) and a year.");
            return;
        }

        // ? Mid, Mids, Midterm and Mid-term all mean the Mid exam; Final and Finals mean Final
        string examWord = match.Groups["exam"].Value.ToLowerInvariant();
        result.ExamType = examWord.StartsWith("mid") ? "Mid" : "Final";

        string season = match.Groups["season"].Value;
        string seasonTitle = char.ToUpperInvariant(season[0]) + season.Substring(1).ToLowerInvariant();
        result.SessionName = seasonTitle + " " + match.Groups["year"].Value;
    }

    // * B6: first exam date, checked against the weekday in A6 and the dates below it
    private static void ReadFirstExamDate(IXLWorksheet worksheet, DatesheetReadResult result)
    {
        IXLCell dateCell = worksheet.Cell(FirstDateCell);
        if (dateCell.HasFormula)
        {
            result.Errors.Add("B6 contains a formula. Type the first exam date as a value, for example 26-10-2026.");
            return;
        }

        DateOnly? firstDate = ReadDate(dateCell);
        if (firstDate == null)
        {
            string text = dateCell.GetFormattedString().Trim();
            result.Errors.Add(text.Length == 0
                ? "B6 of the first worksheet is empty. It must hold the first exam date, for example 26-10-2026."
                : $"B6 ('{text}') is not a date. Write it as dd-MM-yyyy, for example 26-10-2026.");
            return;
        }

        result.FirstExamDate = firstDate;

        // ? A6 normally holds the weekday ("Mon"); a mismatch usually means a typing error
        string dayText = worksheet.Cell(FirstDayCell).GetFormattedString().Trim();
        string expectedDay = firstDate.Value.DayOfWeek.ToString();
        if (dayText.Length >= 3 && !expectedDay.StartsWith(dayText.Substring(0, 3), StringComparison.OrdinalIgnoreCase))
        {
            result.Warnings.Add($"A6 says '{dayText}' but {firstDate.Value:dd-MM-yyyy} is a {expectedDay}. Check the first exam date.");
        }

        // ? B6 should be the earliest date on the sheet
        int lastRow = worksheet.LastRowUsed()?.RowNumber() ?? FirstDateRow;
        for (int row = FirstDateRow + 1; row <= lastRow; row++)
        {
            DateOnly? laterRowDate = ReadDate(worksheet.Cell(row, DateColumn));
            if (laterRowDate != null && laterRowDate.Value < firstDate.Value)
            {
                result.Warnings.Add($"B{row} ({laterRowDate.Value:dd-MM-yyyy}) is earlier than B6. B6 is used as the first exam date.");
                break;
            }
        }
    }

    // * A3: start time of the first exam ("Time: 9:00 AM - 10:30 AM")
    private static void ReadStartTime(IXLWorksheet worksheet, DatesheetReadResult result)
    {
        string text = worksheet.Cell(StartTimeCell).GetFormattedString().Trim();
        Match match = TimePattern.Match(text);
        if (!match.Success)
        {
            result.Warnings.Add("A3 has no exam start time (for example 'Time: 9:00 AM - 10:30 AM'), so the deadline is counted from midnight.");
            return;
        }

        int hour = int.Parse(match.Groups["hour"].Value, CultureInfo.InvariantCulture);
        int minute = match.Groups["minute"].Success ? int.Parse(match.Groups["minute"].Value, CultureInfo.InvariantCulture) : 0;
        bool isPm = string.Equals(match.Groups["half"].Value, "PM", StringComparison.OrdinalIgnoreCase);
        if (hour < 1 || hour > 12 || minute > 59)
        {
            result.Warnings.Add($"A3 ('{text}') has an invalid start time, so the deadline is counted from midnight.");
            return;
        }

        // ? 12 AM is midnight and 12 PM is noon
        int hour24 = hour % 12 + (isPm ? 12 : 0);
        result.FirstExamStartTime = new TimeOnly(hour24, minute);
    }

    private static DateOnly? ReadDate(IXLCell cell)
    {
        XLCellValue value = cell.CachedValue;
        if (value.IsDateTime)
        {
            return DateOnly.FromDateTime(value.GetDateTime());
        }

        string text = cell.GetFormattedString().Trim();
        if (DateTime.TryParseExact(text, DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime parsed))
        {
            return DateOnly.FromDateTime(parsed);
        }

        return null;
    }
}
