using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using POS.Web.Authorization;
using POS.Web.Models.Enums;
using POS.Web.Services.Catalog;
using POS.Web.Services.Common;
using POS.Web.Services.Media;
using POS.Web.Services.Purchasing;
using POS.Web.Services.Settings;
using POS.Web.ViewModels;

namespace POS.Web.Controllers;

[Authorize]
public class ProductsController(
    IProductService productService, ICategoryService categoryService, ITagService tagService, IInventoryService inventoryService,
    ISupplierService supplierService, IStoreService storeService, IProductImageService productImageService,
    ISettingsService settingsService)
    : Controller
{

    public async Task<IActionResult> Index(string? search, int? categoryId, int? tagId, int? storeId, bool includeInactive = false, int page = 1)
    {
        var withoutTag = tagId == 0;
        var filter = new ProductFilter(search, categoryId, includeInactive, tagId is > 0 ? tagId : null, withoutTag, storeId);
        ViewData["Search"] = search;
        ViewData["CategoryId"] = categoryId;
        ViewData["TagId"] = tagId;
        ViewData["StoreId"] = storeId;
        ViewData["IncludeInactive"] = includeInactive;
        ViewData["WithoutTag"] = withoutTag;
        ViewData["Categories"] = await categoryService.GetAllAsync(includeInactive: true);
        ViewData["Tags"] = await tagService.GetAllAsync(includeInactive: true);
        ViewData["Stores"] = await storeService.GetAllAsync(includeInactive: true);
        return View(await productService.GetPagedForListAsync(filter, page));
    }

    public async Task<IActionResult> Details(int id, int page = 1)
    {
        var product = await productService.GetByIdAsync(id);
        if (product is null)
        {
            return NotFound();
        }

        ViewData["Movements"] = await inventoryService.GetMovementsForProductPagedAsync(id, page);
        return View(product);
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        var model = new ProductFormViewModel();
        await PopulateFormLookupsAsync(model);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ProductFormViewModel model)
    {
        if (!ModelState.IsValid)
        {
            await PopulateFormLookupsAsync(model);
            return View(model);
        }

        try
        {
            string? imageUrl = null;
            string? imagePublicId = null;
            if (model.ImageFile is { Length: > 0 } imageFile)
            {
                if (!ImageFileValidator.TryValidate(imageFile, out var imageError))
                {
                    ModelState.AddModelError(nameof(model.ImageFile), imageError!);
                    await PopulateFormLookupsAsync(model);
                    return View(model);
                }

                await using var stream = imageFile.OpenReadStream();
                var uploaded = await productImageService.UploadAsync(stream, imageFile.FileName);
                imageUrl = uploaded.Url;
                imagePublicId = uploaded.PublicId;
            }

            var request = new ProductCreateRequest(
                model.Barcode, model.SKU, model.Name, model.CategoryIds, model.SupplierId,
                model.CostPrice, model.SellingPrice, model.MinimumSellingPrice,
                model.InitialStockQuantity, model.TagId, model.StoreId, model.Location,
                imageUrl, imagePublicId);
            var product = await productService.CreateAsync(request, this.GetCurrentUserId());
            TempData["Success"] = "تم إضافة المنتج بنجاح. يمكنك الآن طباعة ملصق الباركود.";
            return RedirectToAction(nameof(Details), new { id = product.Id });
        }
        catch (InvalidOperationException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            await PopulateFormLookupsAsync(model);
            return View(model);
        }
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var product = await productService.GetByIdAsync(id);
        if (product is null)
        {
            return NotFound();
        }

        var model = new ProductFormViewModel
        {
            Id = product.Id,
            Barcode = product.Barcode,
            SKU = product.SKU,
            Name = product.Name,
            CategoryIds = product.Categories.Select(c => c.Id).ToList(),
            TagId = product.TagId,
            SupplierId = product.SupplierId,
            StoreId = product.StoreId,
            Location = product.Location,
            CostPrice = product.CostPrice,
            SellingPrice = product.SellingPrice,
            MinimumSellingPrice = product.MinimumSellingPrice,
            ImageUrl = product.ImageUrl,
        };
        await PopulateFormLookupsAsync(model);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, ProductFormViewModel model)
    {
        if (!ModelState.IsValid)
        {
            await PopulateFormLookupsAsync(model);
            return View(model);
        }

        if (model.ImageFile is { Length: > 0 } newImage && !ImageFileValidator.TryValidate(newImage, out var imageError))
        {
            ModelState.AddModelError(nameof(model.ImageFile), imageError!);
            await PopulateFormLookupsAsync(model);
            return View(model);
        }

        try
        {
            await productService.UpdateDetailsAsync(
                id, model.Barcode, model.SKU, model.Name, model.CategoryIds, model.SupplierId, model.TagId,
                this.GetCurrentUserId(), model.StoreId, model.Location);
            await productService.UpdatePricingAsync(id, model.CostPrice, model.SellingPrice, model.MinimumSellingPrice, this.GetCurrentUserId(), "تعديل يدوي");

            if (model.ImageFile is { Length: > 0 } imageFile)
            {
                var existing = await productService.GetByIdAsync(id);
                await using var stream = imageFile.OpenReadStream();
                var uploaded = await productImageService.UploadAsync(stream, imageFile.FileName);
                await productService.UpdateImageAsync(id, uploaded.Url, uploaded.PublicId);

                if (!string.IsNullOrEmpty(existing?.ImagePublicId))
                {
                    await productImageService.DeleteAsync(existing.ImagePublicId);
                }
            }

            TempData["Success"] = "تم تحديث المنتج بنجاح.";
            return RedirectToAction(nameof(Index));
        }
        catch (Exception ex) when (ex is InvalidOperationException or KeyNotFoundException)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            await PopulateFormLookupsAsync(model);
            return View(model);
        }
    }

    [HttpGet]
    public async Task<IActionResult> GenerateBarcode()
    {
        var random = Random.Shared;
        string barcode;
        do
        {
            barcode = GenerateEan13(random);
        }
        while (await productService.GetByBarcodeAsync(barcode) is not null);

        return Json(new { barcode });
    }

    // Lets other screens (e.g. the purchase invoice form) register a brand-new product inline,
    // without a full round trip through the Products/Create page. Stock always starts at zero here:
    // whatever brought the caller here (a purchase invoice, a stock take, ...) is responsible for it.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> QuickCreate([FromBody] QuickCreateProductRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Barcode) || string.IsNullOrWhiteSpace(request.Name)
            || request.CategoryIds is null || request.CategoryIds.Count == 0 || request.TagId is not > 0)
        {
            return BadRequest(new { message = "الباركود والاسم والفئة والوسم مطلوبة." });
        }

        try
        {
            var product = await productService.CreateAsync(
                new ProductCreateRequest(
                    request.Barcode.Trim(), request.SKU, request.Name.Trim(), request.CategoryIds, request.SupplierId,
                    request.CostPrice, request.SellingPrice, request.MinimumSellingPrice, 0, request.TagId,
                    request.StoreId, request.Location),
                this.GetCurrentUserId());

            return Json(new
            {
                id = product.Id, name = product.Name, barcode = product.Barcode, costPrice = product.CostPrice,
                sellingPrice = product.SellingPrice,
            });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    // Resolves a scanned barcode, typed product id, or product name to a product, for item-entry rows
    // (e.g. purchase invoice lines) that accept any of them without a dropdown.
    [HttpGet]
    public async Task<IActionResult> LookupProduct(string code)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return NotFound();
        }

        var term = code.Trim();
        var product = int.TryParse(term, out var id) ? await productService.GetByIdAsync(id) : null;
        product ??= await productService.GetByBarcodeAsync(term);

        if (product is null)
        {
            var matches = (await productService.GetAllAsync(new ProductFilter(Search: term)))
                .Where(p => p.Name.Contains(term, StringComparison.OrdinalIgnoreCase))
                .ToList();
            product = matches.FirstOrDefault(p => p.Name.Equals(term, StringComparison.OrdinalIgnoreCase))
                ?? matches.FirstOrDefault();
        }

        if (product is null)
        {
            return NotFound();
        }

        return Json(new
        {
            id = product.Id, name = product.Name, barcode = product.Barcode, costPrice = product.CostPrice,
            sellingPrice = product.SellingPrice,
        });
    }

    // Type-ahead suggestions for item-entry rows: matches product name, barcode, SKU, or id.
    [HttpGet]
    public async Task<IActionResult> SearchProducts(string? q)
    {
        if (string.IsNullOrWhiteSpace(q))
        {
            return Json(Array.Empty<object>());
        }

        var term = q.Trim();
        var matches = await productService.GetAllAsync(new ProductFilter(Search: term));

        if (int.TryParse(term, out var id) && await productService.GetByIdAsync(id) is { } byId
            && matches.All(p => p.Id != byId.Id))
        {
            matches.Insert(0, byId);
        }

        var result = matches
            .OrderByDescending(p => p.Name.Equals(term, StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(p => p.Barcode.Equals(term, StringComparison.OrdinalIgnoreCase))
            .ThenBy(p => p.Name)
            .Take(10)
            .Select(p => new
            {
                id = p.Id, name = p.Name, barcode = p.Barcode, costPrice = p.CostPrice,
                sellingPrice = p.SellingPrice,
            });

        return Json(result);
    }

    [HttpGet]
    public async Task<IActionResult> PrintLabels(int id, int copies = 12, int? layoutId = null)
    {
        var product = await productService.GetByIdAsync(id);
        if (product is null)
        {
            return NotFound();
        }

        var layouts = await settingsService.GetPaperLayoutsAsync(PaperLayoutType.Label);
        var layout = layouts.FirstOrDefault(l => l.Id == layoutId)
            ?? layouts.FirstOrDefault(l => l.IsDefault)
            ?? layouts.FirstOrDefault();
        if (layout is null)
        {
            return NotFound();
        }

        ViewData["Copies"] = Math.Clamp(copies, 1, 100);
        ViewData["PaperLayout"] = layout;
        ViewData["PaperLayouts"] = layouts;
        ViewData["PrintParts"] = await settingsService.GetPrintPartsAsync(PaperLayoutType.Label);
        ViewData["BarcodeError"] = BarcodeValidator.TryValidate(product.Barcode, out var barcodeError) ? null : barcodeError;
        return View(product);
    }

    // Generates an EAN-13 barcode in the 200-299 "internal use" prefix range, with a valid check digit.
    private static string GenerateEan13(Random random)
    {
        var digits = new int[13];
        digits[0] = 2;
        for (var i = 1; i < 12; i++)
        {
            digits[i] = random.Next(0, 10);
        }

        var sum = 0;
        for (var i = 0; i < 12; i++)
        {
            sum += digits[i] * (i % 2 == 0 ? 1 : 3);
        }
        digits[12] = (10 - (sum % 10)) % 10;

        return string.Concat(digits);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleStatus(int id, EntityStatus currentStatus)
    {
        var newStatus = currentStatus == EntityStatus.Active ? EntityStatus.Inactive : EntityStatus.Active;
        await productService.SetStatusAsync(id, newStatus, this.GetCurrentUserId());
        TempData["Success"] = "تم تحديث حالة المنتج.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    [Authorize(Roles = "SuperAdmin,Admin")]
    public async Task<IActionResult> AdjustStock(int id)
    {
        var product = await productService.GetByIdAsync(id);
        if (product is null)
        {
            return NotFound();
        }

        return View(new StockAdjustmentFormViewModel { ProductId = id, ProductName = product.Name });
    }

    [HttpPost]
    [Authorize(Roles = "SuperAdmin,Admin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AdjustStock(StockAdjustmentFormViewModel model)
    {
        if (!ModelState.IsValid || model.QuantityChange == 0)
        {
            if (model.QuantityChange == 0)
            {
                ModelState.AddModelError(nameof(model.QuantityChange), "يجب أن تكون الكمية مختلفة عن صفر.");
            }
            return View(model);
        }

        try
        {
            await inventoryService.AdjustStockAsync(model.ProductId, model.QuantityChange, model.Type, this.GetCurrentUserId(), reason: model.Reason);
            TempData["Success"] = "تم تعديل المخزون بنجاح.";
            return RedirectToAction(nameof(Details), new { id = model.ProductId });
        }
        catch (Exception ex) when (ex is InvalidOperationException or KeyNotFoundException or ArgumentException)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return View(model);
        }
    }

    private async Task PopulateFormLookupsAsync(ProductFormViewModel model)
    {
        model.Categories = await categoryService.GetAllAsync(includeInactive: true);
        model.Tags = await tagService.GetAllAsync();
        model.Suppliers = await supplierService.GetAllAsync();
        model.Stores = await storeService.GetAllAsync();
    }
}

public record QuickCreateProductRequest(
    string Barcode, string? SKU, string Name, List<int>? CategoryIds,
    decimal CostPrice, decimal SellingPrice, decimal MinimumSellingPrice, int? TagId,
    int? SupplierId = null, int? StoreId = null, string? Location = null);
