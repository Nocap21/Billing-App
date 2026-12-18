namespace BillingApp.Core.Interfaces;

public interface IDocumentCounterRepository
{
    Task<int> GetNextNumberAsync(string name, string financialYear);
}
