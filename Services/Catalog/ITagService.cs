using POS.Web.Models.Entities;
using POS.Web.Models.Enums;
using POS.Web.Services.Common;
using POS.Web.ViewModels;

namespace POS.Web.Services.Catalog;

public record CreateTagRequest(string Name, IReadOnlyCollection<int> CategoryIds, int MinimumStockLevel);
public record UpdateTagRequest(string Name, IReadOnlyCollection<int> CategoryIds, int MinimumStockLevel);

public record TagListItemDto(
    int Id, string Name, string CategoryNames, int StockQuantity, int MinimumStockLevel, EntityStatus Status, int ProductCount);

public record TagLowStockDto(int Id, string Name, int StockQuantity, int MinimumStockLevel);

public interface ITagService
{
    Task<List<Tag>> GetAllAsync(bool includeInactive = false, string? search = null);
    Task<List<TagListItemDto>> GetAllForListAsync(bool includeInactive = false, string? search = null);
    Task<PagedResult<TagListItemDto>> GetPagedForListAsync(bool includeInactive = false, string? search = null, int page = 1, int pageSize = Paging.DefaultPageSize);
    Task<Tag?> GetByIdAsync(int id);
    Task<Tag?> GetForEditAsync(int id);
    Task<Tag> CreateAsync(CreateTagRequest request);
    Task<Tag> UpdateAsync(int id, UpdateTagRequest request);
    Task SetStatusAsync(int id, EntityStatus status);

    /// <summary>Active tags whose summed product stock is at or below the tag-level minimum.</summary>
    Task<List<TagLowStockDto>> GetLowStockAsync();
}
