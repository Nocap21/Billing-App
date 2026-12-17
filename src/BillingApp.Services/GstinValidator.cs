using System.Text.RegularExpressions;

namespace BillingApp.Services;

internal static partial class GstinValidator
{
    [GeneratedRegex(@"^\d{2}$")]
    private static partial Regex StateCodeRegex();

    [GeneratedRegex(@"^[0-9]{2}[A-Z]{5}[0-9]{4}[A-Z]{1}[1-9A-Z]{1}Z[0-9A-Z]{1}$")]
    private static partial Regex GstinRegex();

    public static (bool IsValid, string? NormalizedGstin, string NormalizedStateCode, string? ErrorMessage) Validate(
        string? gstin,
        string stateCode)
    {
        var normalizedStateCode = stateCode?.Trim() ?? string.Empty;
        if (!StateCodeRegex().IsMatch(normalizedStateCode))
        {
            return (false, null, normalizedStateCode, "StateCode must be exactly 2 digits.");
        }

        if (string.IsNullOrWhiteSpace(gstin))
        {
            return (true, null, normalizedStateCode, null);
        }

        var normalizedGstin = gstin.Trim().ToUpperInvariant();
        if (!GstinRegex().IsMatch(normalizedGstin))
        {
            return (false, normalizedGstin, normalizedStateCode,
                "GSTIN must be a valid 15-character format (e.g. 27ABCDE1234F1Z5).");
        }

        if (!string.Equals(normalizedGstin[..2], normalizedStateCode, StringComparison.Ordinal))
        {
            return (false, normalizedGstin, normalizedStateCode,
                "The first two digits of GSTIN must match StateCode.");
        }

        return (true, normalizedGstin, normalizedStateCode, null);
    }
}
