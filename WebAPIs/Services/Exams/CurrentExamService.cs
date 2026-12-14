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

        // ORIGINAL LINQ (kept for reference)
        // VwCurrentExam? current = await _db.VwCurrentExams.AsNoTracking().FirstOrDefaultAsync();
        List<VwCurrentExam> currentRows = await _db.VwCurrentExams
            .FromSqlInterpolated($@"
                SELECT TOP (1)
                    settings_id, active_exam_cycle_id, active_datesheet_id, session_id,
                    session_name, exam_type, revision_number, datesheet_status, updated_at
                FROM dbo.vw_CurrentExam")
            .AsNoTracking()
            .ToListAsync();
        VwCurrentExam? current = currentRows.Count > 0 ? currentRows[0] : null;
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
        // ORIGINAL LINQ (kept for reference)
        // DateTime? dueAt = await _db.VwExamDeadlines.AsNoTracking()
        //     .Where(deadline => deadline.DatesheetId == datesheetId)
        //     .Select(deadline => deadline.DueAt)
        //     .FirstOrDefaultAsync();
        List<DateTime?> dueRows = await _db.Database
            .SqlQuery<DateTime?>($@"
                SELECT TOP (1) due_at AS Value
                FROM dbo.vw_ExamDeadline
                WHERE datesheet_id = {datesheetId}")
            .ToListAsync();
        DateTime? dueAt = dueRows.Count > 0 ? dueRows[0] : null;

        // ORIGINAL LINQ (kept for reference)
        // DateOnly? firstExamDate = await _db.Datesheets.AsNoTracking()
        //     .Where(datesheet => datesheet.DatesheetId == datesheetId)
        //     .Select(datesheet => datesheet.FirstExamDate)
        //     .FirstOrDefaultAsync();
        List<DateOnly?> firstExamDateRows = await _db.Database
            .SqlQuery<DateOnly?>($@"
                SELECT TOP (1) first_exam_date AS Value
                FROM dbo.DATESHEET
                WHERE datesheet_id = {datesheetId}")
            .ToListAsync();
        DateOnly? firstExamDate = firstExamDateRows.Count > 0 ? firstExamDateRows[0] : null;

        response.FirstExamDate = firstExamDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        if (dueAt != null)
        {
            response.SubmissionDueAtUtc = DateTime.SpecifyKind(dueAt.Value, DateTimeKind.Utc);
            response.SubmissionDueAtLocal = _timeZone.FromUtc(dueAt.Value).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
        }

        return response;
    }
}
