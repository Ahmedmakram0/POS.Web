using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using POS.Web.Models.Enums;
using POS.Web.Services.Catalog;
using POS.Web.Services.Common;
using POS.Web.Services.Purchasing;
using POS.Web.Services.Settings;
using POS.Web.ViewModels;
using POS.Web.Authorization;

namespace POS.Web.Controllers;

[Authorize]
public class PurchasesController(
    IPurchaseInvoiceService purchaseInvoiceService, ISupplierService supplierService, ICategoryService categoryService, ITagService tagService, IStoreService storeService,
    ISettingsService settingsService)
    : Controller
{

    public async Task<IActionResult> Index(int page = 1) => View(await purchaseInvoiceService.GetPagedForListAsync(page: page));

    public async Task<IActionResult> Details(int id)
    {
        var invoice = await purchaseInvoiceService.GetByIdAsync(id);
        return invoice is null ? NotFound() : View(invoice);
    }

    [HttpGet]
    public async Task<IActionResult> Create(int? supplierId)
    {
        var model = new PurchaseInvoiceFormViewModel
        {
            SupplierId = supplierId ?? 0,
            Items = new List<PurchaseInvoiceItemFormViewModel> { new() },
        };
        await PopulateFormLookupsAsync(model);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(PurchaseInvoiceFormViewModel model)
    {
        var items = model.Items.Where(i => i.ProductId > 0 && i.Quantity > 0).ToList();
        if (items.Count == 0)
        {
            ModelState.AddModelError(string.Empty, "يجب إضافة صنف واحد على الأقل (تأكد من مسح أو إدخال كود صحيح لكل صنف).");
        }

        if (!ModelState.IsValid)
        {
            await PopulateFormLookupsAsync(model);
            if (model.Items.Count == 0)
            {
                model.Items.Add(new PurchaseInvoiceItemFormViewModel());
            }
            return View(model);
        }

        try
        {
            var request = new CreatePurchaseInvoiceRequest(
                model.SupplierId,
                items.Select(i => new PurchaseItemRequest(i.ProductId, i.Quantity, i.UnitCostPrice, i.SellingPrice)).ToList(),
                model.AmountPaidNow,
                model.PaymentMethod,
                model.SupplierInvoiceReference);

            var invoice = await purchaseInvoiceService.CreateAsync(request, this.GetCurrentUserId());
            TempData["Success"] = "تم إنشاء فاتورة الشراء بنجاح.";
            return RedirectToAction(nameof(Details), new { id = invoice.Id });
        }
        catch (Exception ex) when (ex is InvalidOperationException or KeyNotFoundException or ArgumentException)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            await PopulateFormLookupsAsync(model);
            return View(model);
        }
    }

    // Batch label printing for selected invoice lines. Default copy count per line is the
    // quantity purchased on that line; the print page lets the user override it (query: copies_<itemId>).
    [HttpGet]
    public async Task<IActionResult> PrintLabels(int id, int[]? items = null, int? layoutId = null)
    {
        var invoice = await purchaseInvoiceService.GetByIdAsync(id);
        if (invoice is null)
        {
            return NotFound();
        }

        var selectedIds = (items ?? Array.Empty<int>()).Distinct().ToHashSet();
        var selectedItems = invoice.Items.Where(i => selectedIds.Contains(i.Id)).OrderBy(i => i.Id).ToList();
        if (selectedItems.Count == 0)
        {
            TempData["Error"] = "اختر صنفاً واحداً على الأقل لطباعة ملصقات الباركود.";
            return RedirectToAction(nameof(Details), new { id });
        }

        var layouts = await settingsService.GetPaperLayoutsAsync(PaperLayoutType.Label);
        var layout = layouts.FirstOrDefault(l => l.Id == layoutId)
            ?? layouts.FirstOrDefault(l => l.IsDefault)
            ?? layouts.FirstOrDefault();
        if (layout is null)
        {
            return NotFound();
        }

        var printParts = await settingsService.GetPrintPartsAsync(PaperLayoutType.Label);

        var model = new PurchaseLabelPrintViewModel
        {
            Invoice = invoice,
            Layout = layout,
            Layouts = layouts,
            OrderedParts = printParts.Where(p => p.Visible).Select(p => p.Key).ToList(),
            SelectedItemIds = string.Join(",", selectedItems.Select(i => i.Id)),
        };

        foreach (var item in selectedItems)
        {
            if (item.Product is null)
            {
                continue;
            }

            var copies = item.Quantity;
            var overrideValue = Request.Query[$"copies_{item.Id}"].ToString();
            if (int.TryParse(overrideValue, out var parsed))
            {
                copies = parsed;
            }

            BarcodeValidator.TryValidate(item.Product.Barcode, out var barcodeError);
            model.Items.Add(new PurchaseLabelItemViewModel
            {
                PurchaseItemId = item.Id,
                Product = item.Product,
                Copies = Math.Clamp(copies, 1, 500),
                StockQuantity = item.Product.StockQuantity,
                BarcodeError = barcodeError,
            });
        }

        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> AddPayment(int id)
    {
        var invoice = await purchaseInvoiceService.GetByIdAsync(id);
        if (invoice is null)
        {
            return NotFound();
        }

        return View(new SupplierPaymentFormViewModel
        {
            InvoiceId = invoice.Id, InvoiceNumber = invoice.InvoiceNumber, Outstanding = invoice.OutstandingAmount,
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddPayment(SupplierPaymentFormViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        try
        {
            await purchaseInvoiceService.AddPaymentAsync(model.InvoiceId, model.Amount, model.Method, this.GetCurrentUserId());
            TempData["Success"] = "تم تسجيل الدفعة بنجاح.";
            return RedirectToAction(nameof(Details), new { id = model.InvoiceId });
        }
        catch (Exception ex) when (ex is InvalidOperationException or KeyNotFoundException or ArgumentException)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return View(model);
        }
    }

    private async Task PopulateFormLookupsAsync(PurchaseInvoiceFormViewModel model)
    {
        model.Suppliers = await supplierService.GetAllAsync();
        model.Categories = await categoryService.GetAllAsync();
        model.Tags = await tagService.GetAllAsync();
        model.Stores = await storeService.GetAllAsync();
    }
}
