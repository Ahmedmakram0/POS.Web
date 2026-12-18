using Microsoft.EntityFrameworkCore;
using POS.Web.Data;
using POS.Web.Models.Entities;
using POS.Web.Services.Common;
using POS.Web.ViewModels;

namespace POS.Web.Services.Catalog;

public class CategoryService(ApplicationDbContext db) : NamedEntityServiceBase<Category>(db), ICategoryService
{
    protected override DbSet<Category> Set => Db.Categories;

    public async Task<List<CategoryListItemDto>> GetAllForListAsync(bool includeInactive = false, string? search = null) =>
        await BuildListQuery(includeInactive, search).ToListAsync();

    public Task<PagedResult<CategoryListItemDto>> GetPagedForListAsync(
        bool includeInactive = false, string? search = null, int page = 1, int pageSize = Paging.DefaultPageSize) =>
        BuildListQuery(includeInactive, search).ToPagedAsync(page, pageSize);

    private IQueryable<CategoryListItemDto> BuildListQuery(bool includeInactive, string? search)
    {
        var query = Db.Categories.AsQueryable();

        if (!includeInactive)
        {
            query = query.Where(c => c.Status == Models.Enums.EntityStatus.Active);
        }
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(c => c.Name.Contains(term));
        }

        return query
            .OrderBy(c => c.Name)
            .ThenBy(c => c.Id)
            .Select(c => new CategoryListItemDto(c.Id, c.Name, c.Status, c.Products.Count));
    }

    public async Task<Category> CreateAsync(CreateCategoryRequest request)
    {
        var category = new Category { Name = request.Name };
        Db.Categories.Add(category);
        await Db.SaveChangesAsync();
        return category;
    }

    public async Task<Category> UpdateAsync(int id, UpdateCategoryRequest request)
    {
        var category = await GetRequiredAsync(id);
        category.Name = request.Name;
        await Db.SaveChangesAsync();
        return category;
    }
}
