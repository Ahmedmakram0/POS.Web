using Microsoft.EntityFrameworkCore;
using POS.Web.Data;
using POS.Web.Models.Entities;
using POS.Web.Models.Enums;
using POS.Web.Services.Audit;
using POS.Web.Services.Common;
using POS.Web.ViewModels;
using System.Text.Json;

namespace POS.Web.Services.Catalog;

public class InventoryService(ApplicationDbContext db, IAuditService audit) : IInventoryService
{
    public async Task<StockMovement> AdjustStockAsync(
        int productId,
        int quantityChange,
        StockMovementType type,
        string performedByUserId,
        string? reference = null,
        string? reason = null)
    {
        if (quantityChange == 0)
        {
            throw new ArgumentOutOfRangeException(nameof(quantityChange), "Quantity change cannot be zero.");
        }

        var product = await db.Products.FirstOrDefaultAsync(p => p.Id == productId)
            ?? throw new KeyNotFoundException($"Product {productId} not found.");

        var before = product.StockQuantity;
        var after = before + quantityChange;
        if (after < 0)
        {
            throw new InvalidOperationException(
                $"Stock adjustment would drive '{product.Name}' below zero (before: {before}, change: {quantityChange}).");
        }

        product.StockQuantity = after;
        product.UpdatedAt = DateTime.UtcNow;

        var movement = new StockMovement
        {
            ProductId = productId,
            Type = type,
            QuantityChange = quantityChange,
            QuantityBefore = before,
            QuantityAfter = after,
            Reference = reference,
            Reason = reason,
            PerformedByUserId = performedByUserId,
        };

        db.StockMovements.Add(movement);
        await db.SaveChangesAsync();

        // Sale and purchase movements are already traceable through their invoices;
        // direct adjustments (manual/damage/correction/returns) get an audit entry.
        if (type is not (StockMovementType.Sale or StockMovementType.Purchase))
        {
            await audit.LogAsync(
                performedByUserId, "StockAdjusted", nameof(Product), productId.ToString(),
                oldValue: JsonSerializer.Serialize(new { StockQuantity = before }),
                newValue: JsonSerializer.Serialize(new
                {
                    StockQuantity = after, Change = quantityChange, Type = type.ToString(), Reference = reference, Reason = reason,
                }));
        }

        return movement;
    }

    public async Task<List<StockMovement>> GetMovementsForProductAsync(int productId) =>
        await db.StockMovements
            .Where(m => m.ProductId == productId)
            .OrderByDescending(m => m.CreatedAt)
            .ToListAsync();

    public Task<PagedResult<StockMovement>> GetMovementsForProductPagedAsync(
        int productId, int page = 1, int pageSize = Paging.DefaultPageSize) =>
        db.StockMovements
            .Where(m => m.ProductId == productId)
            .OrderByDescending(m => m.CreatedAt)
            .ThenByDescending(m => m.Id)
            .ToPagedAsync(page, pageSize);
}
