using System.Globalization;
using Microsoft.EntityFrameworkCore;
using WebAPIs.Data;
using WebAPIs.Models;
using WebAPIs.Models.Datesheets;
using WebAPIs.Services.Common;

namespace WebAPIs.Services.Exams;

// * Reads the current exam (SYSTEM_SETTINGS via vw_CurrentExam) and its deadline (vw_ExamDeadline)
public class CurrentExamService
{
    private readonly BiitDbContext _db;
    private readonly AppTimeZone _timeZone;

    public CurrentExamService(BiitDbContext db, AppTimeZone timeZone)
    {
        _db = db;
        _timeZone = timeZone;
    }

    public async Task<CurrentExamResponse> GetCurrentExamAsync()
    {
        CurrentExamResponse response = new CurrentExamResponse();

        VwCurrentExam? current = await _db.VwCurrentExams.AsNoTracking().FirstOrDefaultAsync();
        if (current == null || current.ActiveExamCycleId == null || current.ActiveDatesheetId == null)
        {
            return response;
        }

        response.IsSet = true;
        response.ExamCycleId = current.ActiveExamCycleId;
        response.DatesheetId = current.ActiveDatesheetId;
        response.RevisionNumber = current.RevisionNumber;
        response.SessionName = current.SessionName;
        response.ExamType = current.ExamType;
        response.SetAtUtc = current.UpdatedAt;

        // ? The deadline view applies the project rule for both session and course-level datesheets
        int datesheetId = current.ActiveDatesheetId.Value;
        DateTime? dueAt = await _db.VwExamDeadlines.AsNoTracking()
            .Where(deadline => deadline.DatesheetId == datesheetId)
            .Select(deadline => deadline.DueAt)
            .FirstOrDefaultAsync();
        DateOnly? firstExamDate = await _db.Datesheets.AsNoTracking()
            .Where(datesheet => datesheet.DatesheetId == datesheetId)
            .Select(datesheet => datesheet.FirstExamDate)
            .FirstOrDefaultAsync();

        response.FirstExamDate = firstExamDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        if (dueAt != null)
        {
            response.SubmissionDueAtUtc = DateTime.SpecifyKind(dueAt.Value, DateTimeKind.Utc);
            response.SubmissionDueAtLocal = _timeZone.FromUtc(dueAt.Value).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
        }

        return response;
    }
}
