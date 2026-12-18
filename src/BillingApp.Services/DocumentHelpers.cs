using BillingApp.Core.Common;
using BillingApp.Core.Interfaces;

namespace BillingApp.Services;

internal static class DocumentHelpers
{
    public static decimal RoundMoney(decimal value)
        => decimal.Round(value, 2, MidpointRounding.AwayFromZero);

    public static DateTime NormalizeUtc(DateTime dateTime)
    {
        return dateTime.Kind switch
        {
            DateTimeKind.Utc => dateTime,
            DateTimeKind.Local => dateTime.ToUniversalTime(),
            _ => DateTime.SpecifyKind(dateTime, DateTimeKind.Utc)
        };
    }

    public static (DateTime? UtcFrom, DateTime? UtcTo) BuildDateRangeUtc(DateTime? fromDate, DateTime? toDate)
    {
        DateTime? utcFrom = fromDate.HasValue
            ? DateTime.SpecifyKind(fromDate.Value.Date, DateTimeKind.Utc)
            : null;
        DateTime? utcTo = toDate.HasValue
            ? DateTime.SpecifyKind(toDate.Value.Date.AddDays(1).AddTicks(-1), DateTimeKind.Utc)
            : null;

        return (utcFrom, utcTo);
    }

    public static DateTime GetTodayIstDate()
    {
        var istNow = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, GetIndiaTimeZone());
        return istNow.Date;
    }

    public static DateTime GetTodayIstDateAsUtc()
        => DateTime.SpecifyKind(GetTodayIstDate(), DateTimeKind.Utc);

    public static DateTime ToIndiaDate(DateTime utcDate)
    {
        var normalizedUtc = NormalizeUtc(utcDate);
        return TimeZoneInfo.ConvertTimeFromUtc(normalizedUtc, GetIndiaTimeZone()).Date;
    }

    public static string GetIndiaFinancialYear(DateTime utcDate)
    {
        var istZone = GetIndiaTimeZone();
        var normalizedUtc = DateTime.SpecifyKind(utcDate, DateTimeKind.Utc);
        var istDate = TimeZoneInfo.ConvertTimeFromUtc(normalizedUtc, istZone);
        var startYear = istDate.Month >= 4 ? istDate.Year : istDate.Year - 1;
        var endYearShort = (startYear + 1) % 100;
        return $"{startYear}-{endYearShort:D2}";
    }

    public static TimeZoneInfo GetIndiaTimeZone()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("India Standard Time");
        }
        catch (TimeZoneNotFoundException)
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata");
            }
            catch (TimeZoneNotFoundException)
            {
                return TimeZoneInfo.CreateCustomTimeZone("IST", TimeSpan.FromHours(5.5), "India Standard Time", "IST");
            }
        }
    }

    public static string? TrimOrNull(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    public static bool TryDecodeRowVersion(string? encoded, out byte[] rowVersion)
    {
        if (string.IsNullOrWhiteSpace(encoded))
        {
            rowVersion = [];
            return false;
        }

        try
        {
            rowVersion = Convert.FromBase64String(encoded);
            return rowVersion.Length > 0;
        }
        catch (FormatException)
        {
            rowVersion = [];
            return false;
        }
    }

    public static async Task<ServiceResult<T>> ExecuteWithRetryAsync<T>(
        IUnitOfWork unitOfWork,
        Func<Task<ServiceResult<T>>> operation,
        string fallbackConflictMessage,
        int maxAttempts = 3)
    {
        string lastConflictMessage = fallbackConflictMessage;

        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            try
            {
                return await operation();
            }
            catch (ConcurrencyConflictException ex)
            {
                lastConflictMessage = ex.Message;
                unitOfWork.ClearChangeTracker();
            }
            catch (DuplicateRecordException ex)
            {
                lastConflictMessage = ex.Message;
                unitOfWork.ClearChangeTracker();
            }
        }

        return ServiceResult<T>.Conflict(lastConflictMessage);
    }
}
