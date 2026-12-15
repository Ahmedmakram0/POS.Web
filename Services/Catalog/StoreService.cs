using Microsoft.EntityFrameworkCore;
using POS.Web.Data;
using POS.Web.Models.Entities;
using POS.Web.Services.Common;
using POS.Web.ViewModels;

namespace POS.Web.Services.Catalog;

public class StoreService(ApplicationDbContext db) : NamedEntityServiceBase<Store>(db), IStoreService
{
    protected override DbSet<Store> Set => Db.Stores;

    public async Task<PagedResult<StoreListItemDto>> GetAllForListAsync(bool includeInactive = false, string? search = null, int page = 1, int pageSize = 20)
    {
        var query = Db.Stores.AsQueryable();

        if (!includeInactive)
        {
            query = query.Where(s => s.Status == Models.Enums.EntityStatus.Active);
        }
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(s => s.Name.Contains(term));
        }

        var pagedQuery = query
            .OrderBy(s => s.Name)
            .Select(s => new StoreListItemDto(s.Id, s.Name, s.Address, s.Phone, s.Status, s.Products.Count));

        return await PagedResult<StoreListItemDto>.CreateAsync(pagedQuery, page, pageSize);
    }

    public async Task<Store> CreateAsync(CreateStoreRequest request)
    {
        var store = new Store { Name = request.Name, Address = request.Address, Phone = request.Phone };
        Db.Stores.Add(store);
        await Db.SaveChangesAsync();
        return store;
    }

    public async Task<Store> UpdateAsync(int id, UpdateStoreRequest request)
    {
        var store = await GetRequiredAsync(id);
        store.Name = request.Name;
        store.Address = request.Address;
        store.Phone = request.Phone;
        await Db.SaveChangesAsync();
        return store;
    }
}
