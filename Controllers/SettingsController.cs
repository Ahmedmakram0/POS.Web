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

    public async Task<IActionResult> PrintParts(PaperLayoutType documentType = PaperLayoutType.Receipt)
    {
        if (!Enum.IsDefined(documentType))
        {
            return NotFound();
        }

        return View(await BuildPrintPartsViewModelAsync(documentType));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SavePrintParts(PaperLayoutType documentType, string? partsJson)
    {
        if (!Enum.IsDefined(documentType))
        {
            TempData["Error"] = "نوع المستند غير صحيح.";
            return RedirectToAction(nameof(Index));
        }

        var error = await settingsService.SavePrintPartsAsync(documentType, partsJson ?? string.Empty);
        if (error is not null)
        {
            TempData["Error"] = error;
            return RedirectToAction(nameof(PrintParts), new { documentType });
        }

        TempData["Success"] = documentType == PaperLayoutType.Label
            ? "تم حفظ أجزاء ملصق الباركود."
            : "تم حفظ أجزاء الفاتورة.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPrintParts(PaperLayoutType documentType)
    {
        if (!Enum.IsDefined(documentType))
        {
            TempData["Error"] = "نوع المستند غير صحيح.";
            return RedirectToAction(nameof(Index));
        }

        var error = await settingsService.ResetPrintPartsAsync(documentType);
        TempData[error is null ? "Success" : "Error"] = error ?? "تمت استعادة الترتيب الافتراضي لأجزاء الطباعة.";
        return RedirectToAction(nameof(PrintParts), new { documentType });
    }

    private async Task<PrintPartsViewModel> BuildPrintPartsViewModelAsync(PaperLayoutType documentType)
    {
        var saved = await settingsService.GetPrintPartsAsync(documentType);
        var savedByKey = saved.ToDictionary(p => p.Key, p => p.Visible, StringComparer.Ordinal);

        return new PrintPartsViewModel
        {
            DocumentType = documentType,
            DocumentTitle = documentType == PaperLayoutType.Label ? "أجزاء ملصق الباركود" : "أجزاء الفاتورة",
            PreviewLayout = await settingsService.GetDefaultPaperLayoutAsync(documentType),
            Parts = PrintPartCatalog.GetDefinitions(documentType)
                .Select(d => new PrintPartOptionViewModel
                {
                    Key = d.Key,
                    Label = d.Label,
                    IsRequired = d.IsRequired,
                    IsVisible = d.IsRequired || (savedByKey.TryGetValue(d.Key, out var visible) && visible),
                })
                .ToList(),
        };
    }
}
