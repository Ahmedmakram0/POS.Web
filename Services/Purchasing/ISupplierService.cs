using POS.Web.Models.Entities;
using POS.Web.Models.Enums;
using POS.Web.Services.Common;
using POS.Web.ViewModels;

namespace POS.Web.Services.Purchasing;

public record CreateSupplierRequest(string Name, string? Phone, string? Email, string? Address, string? Notes);
public record UpdateSupplierRequest(string Name, string? Phone, string? Email, string? Address, string? Notes);
public record SupplierListItemDto(int Id, string Name, string? Phone, EntityStatus Status);

public interface ISupplierService
{
    Task<List<Supplier>> GetAllAsync(bool includeInactive = false, string? search = null);
    Task<List<SupplierListItemDto>> GetAllForListAsync(bool includeInactive = false, string? search = null);
    Task<PagedResult<SupplierListItemDto>> GetPagedForListAsync(bool includeInactive = false, string? search = null, int page = 1, int pageSize = Paging.DefaultPageSize);
    Task<Supplier?> GetByIdAsync(int id);
    Task<Supplier> CreateAsync(CreateSupplierRequest request);
    Task<Supplier> UpdateAsync(int id, UpdateSupplierRequest request);
    Task SetStatusAsync(int id, EntityStatus status);
    Task<decimal> GetOutstandingBalanceAsync(int supplierId);
}
