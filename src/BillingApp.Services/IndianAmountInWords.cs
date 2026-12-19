namespace BillingApp.Services;

/// <summary>
/// Converts monetary amounts (0.00 to 99,99,99,999.99) into words using the Indian numbering system.
/// </summary>
public static class IndianAmountInWords
{
    private const decimal MaxSupportedAmount = 999_999_999.99m;

    private static readonly string[] Units =
    [
        "Zero", "One", "Two", "Three", "Four", "Five", "Six", "Seven", "Eight", "Nine",
        "Ten", "Eleven", "Twelve", "Thirteen", "Fourteen", "Fifteen", "Sixteen",
        "Seventeen", "Eighteen", "Nineteen"
    ];

    private static readonly string[] Tens =
    [
        "", "", "Twenty", "Thirty", "Forty", "Fifty", "Sixty", "Seventy", "Eighty", "Ninety"
    ];

    public static string Convert(decimal amount)
    {
        var rounded = decimal.Round(amount, 2, MidpointRounding.AwayFromZero);
        if (rounded < 0m || rounded > MaxSupportedAmount)
        {
            throw new ArgumentOutOfRangeException(
                nameof(amount),
                amount,
                $"Amount must be between 0 and {MaxSupportedAmount:N2}.");
        }

        var rupees = (long)Math.Floor(rounded);
        var paise = (int)((rounded - rupees) * 100m);

        if (rupees == 0 && paise == 0)
        {
            return "Rupees Zero Only";
        }

        if (rupees == 0)
        {
            return $"{ConvertTwoDigits(paise)} Paise Only";
        }

        var rupeeWords = ConvertWholeNumber(rupees);
        return paise > 0
            ? $"Rupees {rupeeWords} and {ConvertTwoDigits(paise)} Paise Only"
            : $"Rupees {rupeeWords} Only";
    }

    private static string ConvertWholeNumber(long number)
    {
        var parts = new List<string>();

        var crores = number / 10_000_000;
        if (crores > 0)
        {
            parts.Add($"{ConvertTwoDigits((int)crores)} Crore");
            number %= 10_000_000;
        }

        var lakhs = number / 100_000;
        if (lakhs > 0)
        {
            parts.Add($"{ConvertTwoDigits((int)lakhs)} Lakh");
            number %= 100_000;
        }

        var thousands = number / 1_000;
        if (thousands > 0)
        {
            parts.Add($"{ConvertTwoDigits((int)thousands)} Thousand");
            number %= 1_000;
        }

        var hundreds = number / 100;
        if (hundreds > 0)
        {
            parts.Add($"{Units[hundreds]} Hundred");
            number %= 100;
        }

        if (number > 0)
        {
            parts.Add(ConvertTwoDigits((int)number));
        }

        return string.Join(" ", parts);
    }

    private static string ConvertTwoDigits(int number)
    {
        if (number < 20)
        {
            return Units[number];
        }

        var ten = Tens[number / 10];
        var unit = number % 10;
        return unit > 0 ? $"{ten} {Units[unit]}" : ten;
    }
}
