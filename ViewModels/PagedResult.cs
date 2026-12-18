namespace POS.Web.ViewModels;

// Generic page envelope returned by paged service methods and consumed by list views.
public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount)
{
    public static int ComputeTotalPages(int totalCount, int pageSize) =>
        totalCount == 0 ? 1 : (int)Math.Ceiling(totalCount / (double)Math.Max(1, pageSize));

    public int TotalPages => ComputeTotalPages(TotalCount, PageSize);

    public int CurrentPage => Math.Clamp(Page, 1, TotalPages);

    public bool HasPrevious => CurrentPage > 1;

    public bool HasNext => CurrentPage < TotalPages;

    public int FirstItemNumber => TotalCount == 0 ? 0 : (CurrentPage - 1) * PageSize + 1;

    public int LastItemNumber => Math.Min(CurrentPage * PageSize, TotalCount);
}

// Model for Views/Shared/_Pagination.cshtml. Page links are built by merging the current
// route values (e.g. Details id) and query string (filters) with a replaced `page` param.
public sealed record PaginationModel(int Page, int PageSize, int TotalCount, string PageParam = "page")
{
    public int TotalPages => PagedResult<object>.ComputeTotalPages(TotalCount, PageSize);

    public int CurrentPage => Math.Clamp(Page, 1, TotalPages);

    public bool HasPrevious => CurrentPage > 1;

    public bool HasNext => CurrentPage < TotalPages;

    public int FirstItemNumber => TotalCount == 0 ? 0 : (CurrentPage - 1) * PageSize + 1;

    public int LastItemNumber => Math.Min(CurrentPage * PageSize, TotalCount);
}
