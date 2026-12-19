using Microsoft.EntityFrameworkCore;
using POS.Web.Data;
using POS.Web.Models.Entities;
using POS.Web.Models.Enums;
using POS.Web.Services.Common;
using POS.Web.ViewModels;

namespace POS.Web.Services.Catalog;

public class TagService(ApplicationDbContext db) : NamedEntityServiceBase<Tag>(db), ITagService
{
    protected override DbSet<Tag> Set => Db.Tags;

    public async Task<List<TagListItemDto>> GetAllForListAsync(bool includeInactive = false, string? search = null) =>
        await BuildListQuery(includeInactive, search).ToListAsync();

    public Task<PagedResult<TagListItemDto>> GetPagedForListAsync(
        bool includeInactive = false, string? search = null, int page = 1, int pageSize = Paging.DefaultPageSize) =>
        BuildListQuery(includeInactive, search).ToPagedAsync(page, pageSize);

    private IQueryable<TagListItemDto> BuildListQuery(bool includeInactive, string? search)
    {
        var query = Db.Tags.Include(t => t.Category).AsQueryable();

        if (!includeInactive)
        {
            query = query.Where(t => t.Status == EntityStatus.Active);
        }
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(t => t.Name.Contains(term) || (t.Category != null && t.Category.Name.Contains(term)));
        }

        return query
            .OrderBy(t => t.Name)
            .ThenBy(t => t.Id)
            .Select(t => new TagListItemDto(
                t.Id, t.Name, t.Category!.Name,
                t.Products.Sum(p => (int?)p.StockQuantity) ?? 0,
                t.MinimumStockLevel, t.Status, t.Products.Count));
    }

    private async Task<string> ValidateAndNormalizeNameAsync(string? name, int? excludeId = null)
    {
        var normalized = name?.Trim() ?? string.Empty;
        if (normalized.Length == 0)
        {
            throw new InvalidOperationException("اسم الوسم مطلوب.");
        }

        if (normalized.Length > 200)
        {
            throw new InvalidOperationException("اسم الوسم أطول من الحد المسموح (200 حرف).");
        }

        var duplicate = await Db.Tags.AnyAsync(t => t.Name == normalized && (excludeId == null || t.Id != excludeId));
        if (duplicate)
        {
            throw new InvalidOperationException("يوجد وسم بهذا الاسم بالفعل.");
        }

        return normalized;
    }

    private async Task<Category> ResolveCategoryAsync(int categoryId)
    {
        if (categoryId <= 0)
        {
            throw new InvalidOperationException("يجب اختيار الفئة.");
        }

        return await Db.Categories.FirstOrDefaultAsync(c => c.Id == categoryId)
            ?? throw new InvalidOperationException("الفئة المختارة غير موجودة.");
    }

    public async Task<Tag> CreateAsync(CreateTagRequest request)
    {
        if (request.MinimumStockLevel < 0)
        {
            throw new InvalidOperationException("يجب أن يكون الحد الأدنى للمخزون صفر أو أكثر.");
        }

        var name = await ValidateAndNormalizeNameAsync(request.Name);
        var category = await ResolveCategoryAsync(request.CategoryId);

        var tag = new Tag
        {
            Name = name,
            CategoryId = category.Id,
            Category = category,
            MinimumStockLevel = request.MinimumStockLevel,
        };
        Db.Tags.Add(tag);
        await Db.SaveChangesAsync();
        return tag;
    }

    public async Task<Tag> UpdateAsync(int id, UpdateTagRequest request)
    {
        if (request.MinimumStockLevel < 0)
        {
            throw new InvalidOperationException("يجب أن يكون الحد الأدنى للمخزون صفر أو أكثر.");
        }

        var tag = await GetRequiredAsync(id);
        var name = await ValidateAndNormalizeNameAsync(request.Name, id);
        var category = await ResolveCategoryAsync(request.CategoryId);

        tag.Name = name;
        tag.CategoryId = category.Id;
        tag.MinimumStockLevel = request.MinimumStockLevel;
        await Db.SaveChangesAsync();
        return tag;
    }

    public async Task<List<TagLowStockDto>> GetLowStockAsync()
    {
        var rows = await Db.Tags
            .Where(t => t.Status == EntityStatus.Active)
            .Select(t => new
            {
                t.Id,
                t.Name,
                StockQuantity = t.Products.Sum(p => (int?)p.StockQuantity) ?? 0,
                t.MinimumStockLevel,
            })
            .ToListAsync();

        return rows
            .Where(t => t.StockQuantity <= t.MinimumStockLevel)
            .OrderBy(t => t.StockQuantity)
            .ThenBy(t => t.Name)
            .Select(t => new TagLowStockDto(t.Id, t.Name, t.StockQuantity, t.MinimumStockLevel))
            .ToList();
    }
}
