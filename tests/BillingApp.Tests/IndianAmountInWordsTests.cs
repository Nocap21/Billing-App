using BillingApp.Services;

namespace BillingApp.Tests;

public class IndianAmountInWordsTests
{
    [Theory]
    [InlineData(0.00, "Rupees Zero Only")]
    [InlineData(0.50, "Fifty Paise Only")]
    [InlineData(1.00, "Rupees One Only")]
    [InlineData(100.00, "Rupees One Hundred Only")]
    [InlineData(1000.00, "Rupees One Thousand Only")]
    [InlineData(100000.00, "Rupees One Lakh Only")]
    [InlineData(123456.78, "Rupees One Lakh Twenty Three Thousand Four Hundred Fifty Six and Seventy Eight Paise Only")]
    [InlineData(10000000.00, "Rupees One Crore Only")]
    [InlineData(999.99, "Rupees Nine Hundred Ninety Nine and Ninety Nine Paise Only")]
    [InlineData(999999999.99, "Rupees Ninety Nine Crore Ninety Nine Lakh Ninety Nine Thousand Nine Hundred Ninety Nine and Ninety Nine Paise Only")]
    public void Convert_FormatsIndianSystemCorrectly(double input, string expected)
    {
        var amount = Convert.ToDecimal(input);
        var actual = IndianAmountInWords.Convert(amount);
        Assert.Equal(expected, actual);
    }
}
