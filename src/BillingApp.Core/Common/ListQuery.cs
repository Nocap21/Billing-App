namespace BillingApp.Core.Common;

public class ListQuery
{
    public const int DefaultPage = 1;
    public const int DefaultPageSize = 10;
    public const int MaxPageSize = 100;

    public string? Search { get; set; }
    public int Page { get; set; } = DefaultPage;
    public int PageSize { get; set; } = DefaultPageSize;
    public bool? IsActive { get; set; }

    public (string? Search, int Page, int PageSize, bool? IsActive) Normalize()
    {
        var normalizedSearch = string.IsNullOrWhiteSpace(Search) ? null : Search.Trim();
        var normalizedPage = Page < 1 ? DefaultPage : Page;
        var normalizedPageSize = PageSize < 1
            ? DefaultPageSize
            : Math.Min(PageSize, MaxPageSize);

        return (normalizedSearch, normalizedPage, normalizedPageSize, IsActive);
    }
}
