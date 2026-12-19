using Microsoft.EntityFrameworkCore;
using POS.Web.Data;
using POS.Web.Models.Enums;
using POS.Web.Services.Common;
using POS.Web.ViewModels;

namespace POS.Web.Services.Reporting;

public class DashboardService(ApplicationDbContext db, IAppTime clock) : IDashboardService
{
    public async Task<DashboardViewModel> GetDashboardAsync()
    {
        var localToday = clock.LocalToday;
        var (today, tomorrow) = clock.GetUtcRange(localToday);
        var trendStartLocal = localToday.AddDays(-13);
        var (trendStart, _) = clock.GetUtcRange(trendStartLocal);
        var monthStartLocal = new DateTime(localToday.Year, localToday.Month, 1);
        var (monthStart, _) = clock.GetUtcRange(monthStartLocal);

        var todaySales = await db.Sales
            .Where(s => s.CreatedAt >= today && s.CreatedAt < tomorrow && s.Status == SaleStatus.Completed)
            .ToListAsync();

        var monthTotal = await db.Sales
            .Where(s => s.CreatedAt >= monthStart && s.CreatedAt < tomorrow && s.Status == SaleStatus.Completed)
            .SumAsync(s => s.Total);

        var trendRows = await db.Sales
            .Where(s => s.CreatedAt >= trendStart && s.CreatedAt < tomorrow && s.Status == SaleStatus.Completed)
            .Select(s => new { s.CreatedAt, s.Total })
            .ToListAsync();
        var trendByDay = trendRows.GroupBy(s => clock.ToLocalDate(s.CreatedAt)).ToDictionary(g => g.Key, g => g.Sum(x => x.Total));
        var salesTrend = Enumerable.Range(0, 14)
            .Select(offset => DateOnly.FromDateTime(trendStartLocal.AddDays(offset)))
            .Select(date => new DailySalesPoint(date, trendByDay.GetValueOrDefault(date)))
            .ToList();

        var topProducts = (await db.SaleItems
            .Where(si => si.Sale!.CreatedAt >= monthStart && si.Sale.CreatedAt < tomorrow && si.Sale.Status == SaleStatus.Completed)
            .GroupBy(si => si.ProductNameSnapshot)
            .Select(g => new { Name = g.Key, Quantity = g.Sum(x => x.Quantity), Revenue = g.Sum(x => x.LineTotal) })
            .OrderByDescending(x => x.Revenue)
            .Take(5)
            .ToListAsync())
            .Select(x => new TopProductInsight(x.Name, x.Quantity, x.Revenue))
            .ToList();

        var tagStock = await db.Tags
            .Where(t => t.Status == EntityStatus.Active)
            .Select(t => new
            {
                t.Id,
                t.Name,
                StockQuantity = t.Products.Sum(p => (int?)p.StockQuantity) ?? 0,
                t.MinimumStockLevel,
            })
            .ToListAsync();
        var stockAlerts = tagStock
            .Where(t => t.StockQuantity <= t.MinimumStockLevel)
            .OrderBy(t => t.StockQuantity)
            .ThenBy(t => t.Name)
            .Take(8)
            .Select(t => new StockAlertInsight(t.Id, t.Name, t.StockQuantity, t.MinimumStockLevel))
            .ToList();

        var balancesByType = await db.FinancialAccounts.ToDictionaryAsync(a => a.Type, a => a.Balance);

        return new DashboardViewModel
        {
            TodaySalesTotal = todaySales.Sum(s => s.Total),
            TodayTransactionsCount = todaySales.Count,
            MonthSalesTotal = monthTotal,
            TotalProducts = await db.Products.CountAsync(p => p.Status == EntityStatus.Active),
            LowStockTags = tagStock.Count(t => t.StockQuantity > 0 && t.StockQuantity <= t.MinimumStockLevel),
            OutOfStockTags = tagStock.Count(t => t.StockQuantity <= 0),
            TotalCustomers = await db.Customers.CountAsync(c => c.Status == EntityStatus.Active),
            SafeBalance = balancesByType.GetValueOrDefault(FinancialAccountType.CashSafe),
            InstaPayBalance = balancesByType.GetValueOrDefault(FinancialAccountType.InstaPay),
            VodafoneCashBalance = balancesByType.GetValueOrDefault(FinancialAccountType.VodafoneCash),
            CustomerReceivablesBalance = balancesByType.GetValueOrDefault(FinancialAccountType.CustomerReceivables),
            SupplierPayablesBalance = balancesByType.GetValueOrDefault(FinancialAccountType.SupplierPayables),

            SalesTrend = salesTrend,
            TopProducts = topProducts,
            StockAlerts = stockAlerts,
        };
    }
}
