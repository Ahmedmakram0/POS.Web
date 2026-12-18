using Microsoft.EntityFrameworkCore;
using POS.Web.ViewModels;

namespace POS.Web.Services.Common;

public static class Paging
{
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 100;

    // Counts and pages an IQueryable in SQL. Out-of-range page numbers clamp to the last
    // valid page so stale links / bookmarked URLs still render data instead of an empty table.
    public static async Task<PagedResult<T>> ToPagedAsync<T>(this IQueryable<T> query, int page, int pageSize = DefaultPageSize)
    {
        pageSize = Math.Clamp(pageSize, 1, MaxPageSize);
        page = Math.Max(1, page);

        var totalCount = await query.CountAsync();
        var totalPages = PagedResult<T>.ComputeTotalPages(totalCount, pageSize);
        if (page > totalPages)
        {
            page = totalPages;
        }

        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return new PagedResult<T>(items, page, pageSize, totalCount);
    }
}
