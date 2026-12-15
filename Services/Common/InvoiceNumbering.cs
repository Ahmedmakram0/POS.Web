using Microsoft.EntityFrameworkCore;
using POS.Web.Data;

namespace POS.Web.Services.Common;

/// <summary>
/// Assigns per-day sequential invoice numbers (e.g. "S-20260824-0001") in a race-safe way.
/// The number is derived from a live COUNT, so two concurrent requests can compute the same
/// value; the unique index on the invoice-number column rejects the loser, and we simply
/// regenerate and retry until a free number is assigned.
/// </summary>
public static class InvoiceNumbering
{
    public static async Task SaveWithDailySequenceAsync<TEntity>(
        ApplicationDbContext db,
        TEntity entity,
        Action<TEntity, string> applyNumber,
        Func<Task<int>> countAsync,
        Func<int, string> formatNumber,
        int maxAttempts = 5)
        where TEntity : class
    {
        for (var attempt = 1; ; attempt++)
        {
            var count = await countAsync();
            applyNumber(entity, formatNumber(count + 1));
            db.Add(entity);
            try
            {
                await db.SaveChangesAsync();
                return;
            }
            catch (DbUpdateException ex) when (attempt < maxAttempts && IsUniqueViolation(ex))
            {
                // Another request took this number; detach and try the next one.
                db.Entry(entity).State = EntityState.Detached;
            }
        }
    }

    private static bool IsUniqueViolation(DbUpdateException ex)
    {
        for (var inner = ex.InnerException; inner is not null; inner = inner.InnerException)
        {
            var message = inner.Message;
            if (message.Contains("UNIQUE KEY constraint", StringComparison.OrdinalIgnoreCase) ||
                message.Contains("duplicate key", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
