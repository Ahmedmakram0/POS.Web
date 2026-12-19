using Microsoft.EntityFrameworkCore;
using POS.Web.Data;
using POS.Web.Models.Entities;
using POS.Web.Models.Enums;
using POS.Web.Services.Audit;
using POS.Web.Services.Common;
using POS.Web.ViewModels;
using System.Text.Json;

namespace POS.Web.Services.Catalog;

public class ProductService(ApplicationDbContext db, IAuditService audit) : IProductService
{
    public async Task<List<Product>> GetAllAsync(ProductFilter? filter = null)
    {
        var query = ApplyFilter(db.Products.Include(p => p.Categories).Include(p => p.Supplier).Include(p => p.Store).Include(p => p.Tag), filter);
        return await query.OrderBy(p => p.Name).ToListAsync();
    }

    public async Task<List<ProductListItemDto>> GetAllForListAsync(ProductFilter? filter = null) =>
        await BuildListQuery(filter).ToListAsync();

    public Task<PagedResult<ProductListItemDto>> GetPagedForListAsync(
        ProductFilter? filter = null, int page = 1, int pageSize = Paging.DefaultPageSize) =>
        BuildListQuery(filter).ToPagedAsync(page, pageSize);

    private IQueryable<ProductListItemDto> BuildListQuery(ProductFilter? filter) =>
        ApplyFilter(db.Products, filter)
            .OrderBy(p => p.Name)
            .ThenBy(p => p.Id)
            .Select(p => new ProductListItemDto(
                p.Id, p.Barcode, p.Name, p.Categories.Select(c => c.Name).ToList(), p.Store!.Name, p.Location,
                p.SellingPrice, p.StockQuantity, p.Tag != null ? p.Tag.Name : null, p.Status, p.ImageUrl));

    private static IQueryable<Product> ApplyFilter(IQueryable<Product> query, ProductFilter? filter)
    {
        filter ??= new ProductFilter();

        if (!filter.IncludeInactive)
        {
            query = query.Where(p => p.Status == EntityStatus.Active);
        }

        if (filter.CategoryId is int categoryId)
        {
            query = query.Where(p => p.Categories.Any(c => c.Id == categoryId));
        }

        if (filter.TagId is int tagId)
        {
            query = query.Where(p => p.TagId == tagId);
        }
        else if (filter.WithoutTag)
        {
            query = query.Where(p => p.TagId == null);
        }

        if (filter.StoreId is int storeId)
        {
            query = query.Where(p => p.StoreId == storeId);
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var term = filter.Search.Trim();
            query = query.Where(p =>
                p.Name.Contains(term) ||
                p.Barcode.Contains(term) ||
                (p.SKU != null && p.SKU.Contains(term)) ||
                (p.Tag != null && p.Tag.Name.Contains(term)));
        }

        return query;
    }

    public Task<Product?> GetByIdAsync(int id) =>
        db.Products.Include(p => p.Categories).Include(p => p.Supplier).Include(p => p.Store).Include(p => p.Tag).FirstOrDefaultAsync(p => p.Id == id);

    public Task<Product?> GetByBarcodeAsync(string barcode) =>
        db.Products.Include(p => p.Categories).Include(p => p.Store).Include(p => p.Tag).FirstOrDefaultAsync(p => p.Barcode == barcode);

    private async Task<List<Category>> ResolveCategoriesAsync(IReadOnlyCollection<int>? categoryIds)
    {
        var ids = (categoryIds ?? Array.Empty<int>()).Where(id => id > 0).Distinct().ToList();
        if (ids.Count == 0)
        {
            throw new InvalidOperationException("At least one category is required.");
        }

        var categories = await db.Categories.Where(c => ids.Contains(c.Id)).ToListAsync();
        if (categories.Count != ids.Count)
        {
            throw new InvalidOperationException("One or more selected categories were not found.");
        }

        return categories;
    }

    private async Task<Tag> ResolveTagAsync(int? tagId, int? currentTagId = null)
    {
        if (tagId is not > 0)
        {
            throw new InvalidOperationException("يجب اختيار الوسم.");
        }

        var tag = await db.Tags.FirstOrDefaultAsync(t => t.Id == tagId);
        if (tag is null)
        {
            throw new InvalidOperationException("الوسم المختار غير موجود.");
        }

        if (tag.Status != EntityStatus.Active && tag.Id != currentTagId)
        {
            throw new InvalidOperationException("الوسم المختار غير نشط.");
        }

        return tag;
    }

    public async Task<Product> CreateAsync(ProductCreateRequest request, string createdByUserId)
    {
        var barcode = request.Barcode?.Trim() ?? string.Empty;
        if (!BarcodeValidator.TryValidate(barcode, out var barcodeError))
        {
            throw new InvalidOperationException(barcodeError);
        }

        if (await db.Products.AnyAsync(p => p.Barcode == barcode))
        {
            throw new InvalidOperationException($"Barcode '{barcode}' is already in use.");
        }

        var categories = await ResolveCategoriesAsync(request.CategoryIds);
        var tag = await ResolveTagAsync(request.TagId);

        var product = new Product
        {
            Barcode = barcode,
            SKU = request.SKU,
            Name = request.Name,
            Categories = categories,
            TagId = tag.Id,
            SupplierId = request.SupplierId,
            StoreId = request.StoreId,
            Location = request.Location,
            CostPrice = request.CostPrice,
            SellingPrice = request.SellingPrice,
            MinimumSellingPrice = request.MinimumSellingPrice,
            StockQuantity = request.InitialStockQuantity,
            ImageUrl = request.ImageUrl,
            ImagePublicId = request.ImagePublicId,
        };

        db.Products.Add(product);
        await db.SaveChangesAsync();

        db.ProductPriceHistories.Add(new ProductPriceHistory
        {
            ProductId = product.Id,
            CostPrice = product.CostPrice,
            SellingPrice = product.SellingPrice,
            MinimumSellingPrice = product.MinimumSellingPrice,
            ChangedByUserId = createdByUserId,
            ChangeReason = "إنشاء المنتج",
        });

        if (request.InitialStockQuantity > 0)
        {
            db.StockMovements.Add(new StockMovement
            {
                ProductId = product.Id,
                Type = StockMovementType.ManualAdjustment,
                QuantityChange = request.InitialStockQuantity,
                QuantityBefore = 0,
                QuantityAfter = request.InitialStockQuantity,
                Reason = "الرصيد الافتتاحي عند إنشاء المنتج",
                PerformedByUserId = createdByUserId,
            });
        }

        await db.SaveChangesAsync();

        await audit.LogAsync(
            createdByUserId, "ProductCreated", nameof(Product), product.Id.ToString(),
            newValue: JsonSerializer.Serialize(new
            {
                product.Barcode, product.Name, CategoryIds = categories.Select(c => c.Id).OrderBy(id => id).ToList(), product.TagId, product.SupplierId, product.StoreId,
                product.CostPrice, product.SellingPrice, product.MinimumSellingPrice, product.StockQuantity,
            }));

        return product;
    }

    public async Task<Product> UpdateDetailsAsync(
        int id, string barcode, string? sku, string name, IReadOnlyCollection<int> categoryIds, int? supplierId, int? tagId,
        string changedByUserId, int? storeId = null, string? location = null)
    {
        var product = await db.Products.Include(p => p.Categories).FirstOrDefaultAsync(p => p.Id == id)
            ?? throw new KeyNotFoundException($"Product {id} not found.");

        barcode = barcode?.Trim() ?? string.Empty;
        if (!BarcodeValidator.TryValidate(barcode, out var barcodeError))
        {
            throw new InvalidOperationException(barcodeError);
        }

        if (barcode != product.Barcode && await db.Products.AnyAsync(p => p.Barcode == barcode && p.Id != id))
        {
            throw new InvalidOperationException($"Barcode '{barcode}' is already in use.");
        }

        var categories = await ResolveCategoriesAsync(categoryIds);
        var tag = await ResolveTagAsync(tagId, product.TagId);

        var oldValues = JsonSerializer.Serialize(new
        {
            product.Barcode, product.SKU, product.Name,
            CategoryIds = product.Categories.Select(c => c.Id).OrderBy(c => c).ToList(),
            product.TagId, product.SupplierId, product.StoreId, product.Location,
        });

        var targetIds = categories.Select(c => c.Id).ToHashSet();
        foreach (var existing in product.Categories.Where(c => !targetIds.Contains(c.Id)).ToList())
        {
            product.Categories.Remove(existing);
        }
        foreach (var category in categories.Where(c => product.Categories.All(existing => existing.Id != c.Id)))
        {
            product.Categories.Add(category);
        }

        product.Barcode = barcode;
        product.SKU = sku;
        product.Name = name;
        product.TagId = tag.Id;
        product.SupplierId = supplierId;
        product.StoreId = storeId;
        product.Location = location;
        product.UpdatedAt = DateTime.UtcNow;

        await db.SaveChangesAsync();

        await audit.LogAsync(
            changedByUserId, "ProductUpdated", nameof(Product), id.ToString(),
            oldValue: oldValues,
            newValue: JsonSerializer.Serialize(new
            {
                product.Barcode, product.SKU, product.Name,
                CategoryIds = product.Categories.Select(c => c.Id).OrderBy(c => c).ToList(),
                product.TagId, product.SupplierId, product.StoreId, product.Location,
            }));
        return product;
    }

    public async Task<Product> UpdatePricingAsync(
        int id, decimal costPrice, decimal sellingPrice, decimal minimumSellingPrice,
        string changedByUserId, string? changeReason = null)
    {
        var product = await db.Products.FirstOrDefaultAsync(p => p.Id == id)
            ?? throw new KeyNotFoundException($"Product {id} not found.");

        if (product.CostPrice == costPrice && product.SellingPrice == sellingPrice && product.MinimumSellingPrice == minimumSellingPrice)
        {
            return product;
        }

        var now = DateTime.UtcNow;
        var oldPrices = JsonSerializer.Serialize(new { product.CostPrice, product.SellingPrice, product.MinimumSellingPrice });

        var openHistoryEntry = await db.ProductPriceHistories
            .Where(h => h.ProductId == id && h.EffectiveTo == null)
            .OrderByDescending(h => h.EffectiveFrom)
            .FirstOrDefaultAsync();
        if (openHistoryEntry is not null)
        {
            openHistoryEntry.EffectiveTo = now;
        }

        product.CostPrice = costPrice;
        product.SellingPrice = sellingPrice;
        product.MinimumSellingPrice = minimumSellingPrice;
        product.UpdatedAt = now;

        db.ProductPriceHistories.Add(new ProductPriceHistory
        {
            ProductId = id,
            CostPrice = costPrice,
            SellingPrice = sellingPrice,
            MinimumSellingPrice = minimumSellingPrice,
            EffectiveFrom = now,
            ChangedByUserId = changedByUserId,
            ChangeReason = changeReason,
        });

        await db.SaveChangesAsync();

        await audit.LogAsync(
            changedByUserId, "ProductPricingUpdated", nameof(Product), id.ToString(),
            oldValue: oldPrices,
            newValue: JsonSerializer.Serialize(new
            {
                product.CostPrice, product.SellingPrice, product.MinimumSellingPrice, Reason = changeReason,
            }));
        return product;
    }

    public async Task SetStatusAsync(int id, EntityStatus status, string? changedByUserId = null)
    {
        var product = await db.Products.FirstOrDefaultAsync(p => p.Id == id)
            ?? throw new KeyNotFoundException($"Product {id} not found.");

        var oldStatus = product.Status;
        product.Status = status;
        product.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();

        await audit.LogAsync(
            changedByUserId ?? "system", "ProductStatusChanged", nameof(Product), id.ToString(),
            oldValue: JsonSerializer.Serialize(new { Status = oldStatus.ToString() }),
            newValue: JsonSerializer.Serialize(new { Status = status.ToString() }));
    }

    public async Task<Product> UpdateImageAsync(int id, string? imageUrl, string? imagePublicId)
    {
        var product = await db.Products.FirstOrDefaultAsync(p => p.Id == id)
            ?? throw new KeyNotFoundException($"Product {id} not found.");

        product.ImageUrl = imageUrl;
        product.ImagePublicId = imagePublicId;
        product.UpdatedAt = DateTime.UtcNow;

        await db.SaveChangesAsync();
        return product;
    }

}
