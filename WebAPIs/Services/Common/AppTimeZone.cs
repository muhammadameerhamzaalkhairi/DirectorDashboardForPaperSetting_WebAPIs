namespace WebAPIs.Services.Common;

// * The project's time convention: the database stores UTC; people enter and read Pakistan time
// ? Configured by App:TimeZoneId (default Asia/Karachi, UTC+5 with no daylight saving).
public class AppTimeZone
{
    private readonly TimeZoneInfo _timeZone;

    public AppTimeZone(IConfiguration configuration)
    {
        string timeZoneId = configuration.GetValue<string>("App:TimeZoneId") ?? "Asia/Karachi";
        _timeZone = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
    }

    public string Id => _timeZone.Id;

    // * Convert a local (Pakistan) wall-clock time to UTC for storage
    public DateTime ToUtc(DateTime localTime)
    {
        DateTime unspecified = DateTime.SpecifyKind(localTime, DateTimeKind.Unspecified);
        return TimeZoneInfo.ConvertTimeToUtc(unspecified, _timeZone);
    }

    // * Convert a stored UTC time to local (Pakistan) wall-clock time for display
    public DateTime FromUtc(DateTime utcTime)
    {
        DateTime utc = DateTime.SpecifyKind(utcTime, DateTimeKind.Utc);
        return TimeZoneInfo.ConvertTimeFromUtc(utc, _timeZone);
    }
}
