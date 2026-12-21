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

    private record TagListRow(int Id, string Name, int StockQuantity, int MinimumStockLevel, EntityStatus Status, int ProductCount);

    public async Task<List<TagListItemDto>> GetAllForListAsync(bool includeInactive = false, string? search = null)
    {
        var rows = await BuildListQuery(includeInactive, search).ToListAsync();
        return await MapRowsAsync(rows);
    }

    public async Task<PagedResult<TagListItemDto>> GetPagedForListAsync(
        bool includeInactive = false, string? search = null, int page = 1, int pageSize = Paging.DefaultPageSize)
    {
        var paged = await BuildListQuery(includeInactive, search).ToPagedAsync(page, pageSize);
        var items = await MapRowsAsync(paged.Items);
        return new PagedResult<TagListItemDto>(items, paged.Page, paged.PageSize, paged.TotalCount);
    }

    private async Task<List<TagListItemDto>> MapRowsAsync(IReadOnlyList<TagListRow> rows)
    {
        var ids = rows.Select(r => r.Id).ToList();
        var categoriesByTag = (await Db.TagCategories
                .Where(tc => ids.Contains(tc.TagId))
                .Select(tc => new { tc.TagId, tc.Category!.Name })
                .ToListAsync())
            .GroupBy(x => x.TagId)
            .ToDictionary(g => g.Key, g => string.Join("، ", g.Select(x => x.Name).OrderBy(n => n)));

        return rows
            .Select(r => new TagListItemDto(
                r.Id, r.Name, categoriesByTag.GetValueOrDefault(r.Id, string.Empty),
                r.StockQuantity, r.MinimumStockLevel, r.Status, r.ProductCount))
            .ToList();
    }

    private IQueryable<TagListRow> BuildListQuery(bool includeInactive, string? search)
    {
        var query = Db.Tags.AsQueryable();

        if (!includeInactive)
        {
            query = query.Where(t => t.Status == EntityStatus.Active);
        }
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(t => t.Name.Contains(term) || t.Categories.Any(c => c.Name.Contains(term)));
        }

        return query
            .OrderBy(t => t.Name)
            .ThenBy(t => t.Id)
            .Select(t => new TagListRow(
                t.Id, t.Name,
                t.Products.Sum(p => (int?)p.StockQuantity) ?? 0,
                t.MinimumStockLevel, t.Status, t.Products.Count));
    }

    public Task<Tag?> GetForEditAsync(int id) =>
        Db.Tags.Include(t => t.Categories).FirstOrDefaultAsync(t => t.Id == id);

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

    private async Task<List<Category>> ResolveCategoriesAsync(IReadOnlyCollection<int>? categoryIds)
    {
        var distinctIds = (categoryIds ?? Array.Empty<int>()).Where(id => id > 0).Distinct().ToList();
        if (distinctIds.Count == 0)
        {
            throw new InvalidOperationException("يجب اختيار فئة واحدة على الأقل.");
        }

        var categories = await Db.Categories.Where(c => distinctIds.Contains(c.Id)).ToListAsync();
        if (categories.Count != distinctIds.Count)
        {
            throw new InvalidOperationException("بعض الفئات المختارة غير موجودة.");
        }

        return categories;
    }

    public async Task<Tag> CreateAsync(CreateTagRequest request)
    {
        if (request.MinimumStockLevel < 0)
        {
            throw new InvalidOperationException("يجب أن يكون الحد الأدنى للمخزون صفر أو أكثر.");
        }

        var name = await ValidateAndNormalizeNameAsync(request.Name);
        var categories = await ResolveCategoriesAsync(request.CategoryIds);

        var tag = new Tag
        {
            Name = name,
            Categories = categories,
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

        var tag = await Db.Tags.Include(t => t.Categories).FirstOrDefaultAsync(t => t.Id == id)
            ?? throw new KeyNotFoundException($"Tag {id} not found.");
        var name = await ValidateAndNormalizeNameAsync(request.Name, id);
        var categories = await ResolveCategoriesAsync(request.CategoryIds);

        tag.Name = name;
        tag.MinimumStockLevel = request.MinimumStockLevel;
        tag.Categories.Clear();
        foreach (var category in categories)
        {
            tag.Categories.Add(category);
        }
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
