using POS.Web.Models.Entities;
using POS.Web.Models.Enums;
using POS.Web.Services.Common;
using POS.Web.ViewModels;

namespace POS.Web.Services.Customers;

public record CreateCustomerRequest(string Name, string? Phone, string? Address, string? Notes);
public record UpdateCustomerRequest(string Name, string? Phone, string? Address, string? Notes);
public record CustomerListItemDto(int Id, string Name, string? Phone, EntityStatus Status);

public interface ICustomerService
{
    Task<List<Customer>> GetAllAsync(bool includeInactive = false, string? search = null);
    Task<List<CustomerListItemDto>> GetAllForListAsync(bool includeInactive = false, string? search = null);
    Task<PagedResult<CustomerListItemDto>> GetPagedForListAsync(bool includeInactive = false, string? search = null, int page = 1, int pageSize = Paging.DefaultPageSize);
    Task<Customer?> GetByIdAsync(int id);
    Task<Customer> CreateAsync(CreateCustomerRequest request);
    Task<Customer> UpdateAsync(int id, UpdateCustomerRequest request);
    Task SetStatusAsync(int id, EntityStatus status);

    Task<decimal> GetBalanceAsync(int customerId);
    Task<List<CustomerCreditTransaction>> GetCreditHistoryAsync(int customerId);
    Task<PagedResult<CustomerCreditTransaction>> GetCreditHistoryPagedAsync(int customerId, int page = 1, int pageSize = Paging.DefaultPageSize);

    /// <summary>Records a payment against a customer's credit balance and posts it against the cash/digital account.</summary>
    Task<CustomerCreditTransaction> RecordPaymentAsync(int customerId, decimal amount, PaymentMethod method, string recordedByUserId);
}
