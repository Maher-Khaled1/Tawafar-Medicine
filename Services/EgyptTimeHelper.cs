namespace Tawafar_v1.Services;

/// <summary>
/// Converts UTC timestamps to Egypt local time (Africa/Cairo) and evaluates pharmacy operating hours.
/// </summary>
public static class EgyptTimeHelper
{
    private static readonly TimeZoneInfo EgyptTimeZone = ResolveEgyptTimeZone();

    public static DateTime UtcToEgyptLocal(DateTime utcDateTime)
    {
        var utc = utcDateTime.Kind == DateTimeKind.Utc
            ? utcDateTime
            : DateTime.SpecifyKind(utcDateTime, DateTimeKind.Utc);

        return TimeZoneInfo.ConvertTimeFromUtc(utc, EgyptTimeZone);
    }

    public static TimeSpan GetEgyptLocalTimeOfDay(DateTime? utcNow = null)
    {
        return UtcToEgyptLocal(utcNow ?? DateTime.UtcNow).TimeOfDay;
    }

    private static readonly TimeSpan EndOfDayThreshold = new(23, 59, 0);

    public static bool IsOpenNow(TimeSpan openingTime, TimeSpan closingTime, TimeSpan currentLocalTime)
    {
        if (IsAlwaysOpen(openingTime, closingTime))
        {
            return true;
        }

        if (closingTime > openingTime)
        {
            return currentLocalTime >= openingTime && currentLocalTime <= closingTime;
        }

        // Handles overnight hours such as 09:00 -> 02:00.
        return currentLocalTime >= openingTime || currentLocalTime <= closingTime;
    }

    public static string FormatHoursRange(TimeSpan openingTime, TimeSpan closingTime)
    {
        if (IsAlwaysOpen(openingTime, closingTime))
        {
            return "Open 24 hours (24/7)";
        }

        return $"{FormatTimeSpan(openingTime)} - {FormatTimeSpan(closingTime)}";
    }

    private static bool IsAlwaysOpen(TimeSpan openingTime, TimeSpan closingTime) =>
        openingTime == closingTime
        || (openingTime == TimeSpan.Zero && closingTime >= EndOfDayThreshold);

    private static string FormatTimeSpan(TimeSpan time)
    {
        return DateTime.Today.Add(time).ToString("hh:mm tt");
    }

    private static TimeZoneInfo ResolveEgyptTimeZone()
    {
        foreach (var id in new[] { "Africa/Cairo", "Egypt Standard Time" })
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById(id);
            }
            catch (TimeZoneNotFoundException)
            {
            }
            catch (InvalidTimeZoneException)
            {
            }
        }

        return TimeZoneInfo.CreateCustomTimeZone("EgyptFallback", TimeSpan.FromHours(2), "Egypt", "Egypt");
    }
}
