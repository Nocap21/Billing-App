namespace BillingApp.Core.Common;

public class DuplicateRecordException : Exception
{
    public DuplicateRecordException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }
}
