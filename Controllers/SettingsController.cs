using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using POS.Web.Models.Entities;
using POS.Web.Models.Enums;
using POS.Web.Services.Settings;
using POS.Web.ViewModels;

namespace POS.Web.Controllers;

[Authorize(Roles = "SuperAdmin,Admin")]
public class SettingsController(ISettingsService settingsService) : Controller
{
    public async Task<IActionResult> Index()
    {
        var model = new SettingsViewModel
        {
            System = await settingsService.GetSystemSettingsAsync(),
            Receipt = await settingsService.GetReceiptSettingsAsync(),
            Discount = await settingsService.GetDiscountSettingsAsync(),
            PaperLayouts = await settingsService.GetPaperLayoutsAsync(),
        };
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveSystem(SystemSettings model)
    {
        await settingsService.SaveSystemSettingsAsync(model);
        TempData["Success"] = "تم حفظ إعدادات المتجر.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveReceipt(ReceiptSettings model, IFormFile? logoFile)
    {
        var error = await settingsService.SaveReceiptSettingsAsync(model, logoFile);
        if (error is not null)
        {
            TempData["Error"] = error;
            return RedirectToAction(nameof(Index));
        }

        TempData["Success"] = "تم حفظ إعدادات الفاتورة.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveDiscount(DiscountSettings model)
    {
        await settingsService.SaveDiscountSettingsAsync(model);
        TempData["Success"] = "تم حفظ إعدادات الخصومات.";
        return RedirectToAction(nameof(Index));
    }

    public IActionResult CreatePaperLayout(PaperLayoutType documentType = PaperLayoutType.Receipt)
    {
        var model = new PaperLayout
        {
            DocumentType = documentType,
            WidthMm = documentType == PaperLayoutType.Label ? 25m : 80m,
            HeightMm = documentType == PaperLayoutType.Label ? 38m : null,
            MarginTopMm = documentType == PaperLayoutType.Label ? 1m : 2m,
            MarginBottomMm = documentType == PaperLayoutType.Label ? 1m : 2m,
            MarginLeftMm = documentType == PaperLayoutType.Label ? 1m : 2m,
            MarginRightMm = documentType == PaperLayoutType.Label ? 1m : 2m,
        };
        return View("PaperLayoutForm", model);
    }

    public async Task<IActionResult> EditPaperLayout(int id)
    {
        var layout = await settingsService.GetPaperLayoutAsync(id);
        if (layout is null)
        {
            return NotFound();
        }

        return View("PaperLayoutForm", layout);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SavePaperLayout(PaperLayout model)
    {
        var (id, error) = await settingsService.SavePaperLayoutAsync(model);
        if (error is not null)
        {
            ModelState.AddModelError(string.Empty, error);
            return View("PaperLayoutForm", model);
        }

        TempData["Success"] = "تم حفظ إعداد الورق.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetDefaultPaperLayout(int id)
    {
        var error = await settingsService.SetDefaultPaperLayoutAsync(id);
        TempData[error is null ? "Success" : "Error"] = error ?? "تم تعيين إعداد الورق كافتراضي.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeletePaperLayout(int id)
    {
        var error = await settingsService.DeletePaperLayoutAsync(id);
        TempData[error is null ? "Success" : "Error"] = error ?? "تم حذف إعداد الورق.";
        return RedirectToAction(nameof(Index));
    }
}
