using BillingApp.Core.Common;
using BillingApp.Core.DTOs.Stock;

namespace BillingApp.Core.Interfaces;

public interface IStockLedgerService
{
    Task<PagedResultDto<StockLedgerDto>> GetPagedAsync(StockLedgerListQuery query);
}
