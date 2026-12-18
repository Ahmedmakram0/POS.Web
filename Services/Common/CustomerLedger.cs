using Microsoft.EntityFrameworkCore;
using POS.Web.Data;

namespace POS.Web.Services.Common;

/// <summary>
/// Serializes writes to a customer's credit ledger by locking the customer row for the
/// remainder of the current transaction, so concurrent BalanceAfter computations can't
/// read the same previous balance.
/// </summary>
public static class CustomerLedger
{
    public static async Task LockCustomerAsync(ApplicationDbContext db, int customerId)
    {
        await db.Customers
            .FromSqlInterpolated($"SELECT * FROM [Customers] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {customerId}")
            .LoadAsync();
    }

    public static async Task<decimal> GetLastBalanceAsync(ApplicationDbContext db, int customerId)
    {
        return await db.CustomerCreditTransactions
            .Where(t => t.CustomerId == customerId)
            .OrderByDescending(t => t.CreatedAt)
            .ThenByDescending(t => t.Id)
            .Select(t => t.BalanceAfter)
            .FirstOrDefaultAsync();
    }
}
