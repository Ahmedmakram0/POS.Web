using Microsoft.AspNetCore.Mvc;
using POS.Web.Services.Catalog;
using POS.Web.ViewModels;

namespace POS.Web.Components;

public class StockAlertsViewComponent(ITagService tagService) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync()
    {
        var lowStock = await tagService.GetLowStockAsync();

        var vm = new StockAlertsViewModel
        {
            LowStockCount = lowStock.Count(t => t.StockQuantity > 0),
            OutOfStockCount = lowStock.Count(t => t.StockQuantity <= 0),
            Items = lowStock
                .OrderBy(t => t.StockQuantity)
                .ThenBy(t => t.Name)
                .Take(8)
                .Select(t => new StockAlertNotification(t.Id, t.Name, t.StockQuantity, t.MinimumStockLevel))
                .ToList(),
        };

        return View(vm);
    }
}
