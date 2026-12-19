namespace POS.Web.Services.Common;

/// <summary>
/// Configuration-backed clock for local business-day math. All timestamps are stored in UTC;
/// this converts local day boundaries (default Africa/Cairo) to UTC ranges.
/// </summary>
public interface IAppTime
{
    DateTime LocalToday { get; }
    DateOnly LocalTodayDate { get; }
    string LocalDateStamp { get; }

    /// <summary>Returns the UTC [start, end) range covering the given local calendar date.</summary>
    (DateTime StartUtc, DateTime EndUtc) GetUtcRange(DateTime localDate);

    DateOnly ToLocalDate(DateTime utc);

    /// <summary>Converts a UTC timestamp to the configured business time zone (date and time).</summary>
    DateTime ToLocalDateTime(DateTime utc);
}

public class AppTime : IAppTime
{
    private readonly TimeZoneInfo _timeZone;

    public AppTime(IConfiguration configuration)
    {
        var id = configuration["App:TimeZone"];
        _timeZone = TimeZoneInfo.FindSystemTimeZoneById(string.IsNullOrWhiteSpace(id) ? "Africa/Cairo" : id);
    }

    public DateTime LocalToday => TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, _timeZone).Date;
    public DateOnly LocalTodayDate => DateOnly.FromDateTime(LocalToday);
    public string LocalDateStamp => LocalToday.ToString("yyyyMMdd");

    public (DateTime StartUtc, DateTime EndUtc) GetUtcRange(DateTime localDate)
    {
        var localStart = localDate.Date;
        return (ToUtcSafe(localStart), ToUtcSafe(localStart.AddDays(1)));
    }

    public DateOnly ToLocalDate(DateTime utc) => DateOnly.FromDateTime(ToLocalDateTime(utc));

    public DateTime ToLocalDateTime(DateTime utc)
    {
        var utcVerified = DateTime.SpecifyKind(utc, DateTimeKind.Utc);
        return TimeZoneInfo.ConvertTimeFromUtc(utcVerified, _timeZone);
    }

    private DateTime ToUtcSafe(DateTime local)
    {
        var unspecified = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
        if (_timeZone.IsInvalidTime(unspecified))
        {
            // Skipped wall-clock time during a DST jump (e.g. Cairo 00:00 -> 01:00):
            // the day starts at the first valid instant after the gap.
            var afterGap = unspecified.AddHours(1);
            return DateTime.SpecifyKind(afterGap - _timeZone.GetUtcOffset(afterGap), DateTimeKind.Utc);
        }

        return TimeZoneInfo.ConvertTimeToUtc(unspecified, _timeZone);
    }
}
