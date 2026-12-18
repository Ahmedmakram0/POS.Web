using POS.Web.Models.Entities;
using POS.Web.Models.Enums;
using POS.Web.Services.Common;
using POS.Web.ViewModels;

namespace POS.Web.Services.Catalog;

public interface IInventoryService
{
    /// <summary>Applies a stock change to a product and records the movement. Throws if it would drive stock negative.</summary>
    Task<StockMovement> AdjustStockAsync(
        int productId,
        int quantityChange,
        StockMovementType type,
        string performedByUserId,
        string? reference = null,
        string? reason = null);

    Task<List<StockMovement>> GetMovementsForProductAsync(int productId);
    Task<PagedResult<StockMovement>> GetMovementsForProductPagedAsync(int productId, int page = 1, int pageSize = Paging.DefaultPageSize);
}
