using Microsoft.EntityFrameworkCore;
using POS.Web.Data;
using POS.Web.Models.Entities;
using POS.Web.Models.Enums;
using POS.Web.Services.Common;
using POS.Web.ViewModels;

namespace POS.Web.Services.Financial;

public class FinancialAccountService(ApplicationDbContext db) : IFinancialAccountService
{
    private const int MaxConcurrencyAttempts = 3;

    public static readonly Dictionary<FinancialAccountType, string> DefaultNames = new()
    {
        [FinancialAccountType.CashSafe] = "الخزينة النقدية",
        [FinancialAccountType.InstaPay] = "إنستاباي",
        [FinancialAccountType.VodafoneCash] = "فودافون كاش",
        [FinancialAccountType.CustomerReceivables] = "أرصدة العملاء",
        [FinancialAccountType.SupplierPayables] = "أرصدة الموردين",
    };

    public Task<List<FinancialAccount>> GetAllAccountsAsync() =>
        db.FinancialAccounts.OrderBy(a => a.Type).ToListAsync();

    public async Task<List<FinancialTransactionListItemDto>> GetTransactionsAsync(FinancialAccountType? type = null, DateTime? fromUtc = null, DateTime? toUtc = null) =>
        await BuildTransactionQuery(type, fromUtc, toUtc)
            .Take(200)
            .ToListAsync();

    public Task<PagedResult<FinancialTransactionListItemDto>> GetTransactionsPagedAsync(
        FinancialAccountType? type = null, DateTime? fromUtc = null, DateTime? toUtc = null, int page = 1, int pageSize = Paging.DefaultPageSize) =>
        BuildTransactionQuery(type, fromUtc, toUtc)
            .ToPagedAsync(page, pageSize);

    private IQueryable<FinancialTransactionListItemDto> BuildTransactionQuery(
        FinancialAccountType? type, DateTime? fromUtc, DateTime? toUtc)
    {
        var query = db.FinancialTransactions.AsQueryable();

        if (type is FinancialAccountType accountType)
        {
            query = query.Where(t => t.FinancialAccount!.Type == accountType);
        }
        if (fromUtc is DateTime from)
        {
            query = query.Where(t => t.CreatedAt >= from);
        }
        if (toUtc is DateTime to)
        {
            query = query.Where(t => t.CreatedAt <= to);
        }

        return query
            .OrderByDescending(t => t.CreatedAt)
            .ThenByDescending(t => t.Id)
            .Select(t => new FinancialTransactionListItemDto(
                t.CreatedAt, t.FinancialAccount!.Name, t.Type, t.Direction, t.Amount, t.Reference, t.Description));
    }

    public async Task<FinancialAccount> GetOrCreateAccountAsync(FinancialAccountType type)
    {
        var account = await db.FinancialAccounts.FirstOrDefaultAsync(a => a.Type == type);
        if (account is not null)
        {
            return account;
        }

        account = new FinancialAccount { Type = type, Name = DefaultNames[type], Balance = 0 };
        db.FinancialAccounts.Add(account);
        await db.SaveChangesAsync();
        return account;
    }

    public async Task<decimal> GetBalanceAsync(FinancialAccountType type)
    {
        var account = await GetOrCreateAccountAsync(type);
        return account.Balance;
    }

    public async Task<FinancialTransaction> PostAsync(
        FinancialAccountType accountType,
        FinancialTransactionType type,
        TransactionDirection direction,
        decimal amount,
        string createdByUserId,
        string? reference = null,
        string? description = null)
    {
        if (amount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), "Transaction amount must be positive.");
        }

        return await ApplyAsync(accountType, type, direction, amount, createdByUserId, reference, description, requireSufficientBalance: false);
    }

    public async Task<FinancialTransaction> WithdrawAsync(
        FinancialAccountType accountType, FinancialTransactionType type, decimal amount, string createdByUserId, string? description = null)
    {
        if (amount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), "Transaction amount must be positive.");
        }

        return await ApplyAsync(accountType, type, TransactionDirection.Out, amount, createdByUserId, null, description, requireSufficientBalance: true);
    }

    // RowVersion on FinancialAccount acts as an optimistic concurrency token: if another
    // transaction updated the balance first, SaveChanges throws and we re-read and retry
    // (including re-checking the balance for withdrawals) on the fresh row.
    private async Task<FinancialTransaction> ApplyAsync(
        FinancialAccountType accountType,
        FinancialTransactionType type,
        TransactionDirection direction,
        decimal amount,
        string createdByUserId,
        string? reference,
        string? description,
        bool requireSufficientBalance)
    {
        for (var attempt = 1; ; attempt++)
        {
            var account = await GetOrCreateAccountAsync(accountType);

            if (requireSufficientBalance && amount > account.Balance)
            {
                throw new InvalidOperationException($"الرصيد الحالي ({account.Balance:N2}) أقل من مبلغ السحب.");
            }

            account.Balance += direction == TransactionDirection.In ? amount : -amount;

            var transaction = new FinancialTransaction
            {
                FinancialAccountId = account.Id,
                Type = type,
                Direction = direction,
                Amount = amount,
                Reference = reference,
                Description = description,
                CreatedByUserId = createdByUserId,
            };

            db.FinancialTransactions.Add(transaction);

            try
            {
                await db.SaveChangesAsync();
                return transaction;
            }
            catch (DbUpdateConcurrencyException) when (attempt < MaxConcurrencyAttempts)
            {
                db.Entry(transaction).State = EntityState.Detached;
                db.Entry(account).State = EntityState.Detached;
            }
        }
    }
}
