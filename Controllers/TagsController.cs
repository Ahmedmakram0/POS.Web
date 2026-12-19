using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using POS.Web.Models.Enums;
using POS.Web.Services.Catalog;
using POS.Web.ViewModels;

namespace POS.Web.Controllers;

[Authorize]
public class TagsController(ITagService tagService, ICategoryService categoryService) : Controller
{
    public async Task<IActionResult> Index(bool includeInactive = false, string? search = null, int page = 1)
    {
        ViewData["IncludeInactive"] = includeInactive;
        ViewData["Search"] = search;
        return View(await tagService.GetPagedForListAsync(includeInactive, search, page));
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        var model = new TagFormViewModel();
        await PopulateLookupsAsync(model);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(TagFormViewModel model)
    {
        if (!ModelState.IsValid)
        {
            await PopulateLookupsAsync(model);
            return View(model);
        }

        try
        {
            await tagService.CreateAsync(new CreateTagRequest(model.Name, model.CategoryId ?? 0, model.MinimumStockLevel));
            TempData["Success"] = "تم إضافة الوسم بنجاح.";
            return RedirectToAction(nameof(Index));
        }
        catch (InvalidOperationException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            await PopulateLookupsAsync(model);
            return View(model);
        }
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var tag = await tagService.GetByIdAsync(id);
        if (tag is null)
        {
            return NotFound();
        }

        var model = new TagFormViewModel
        {
            Id = tag.Id,
            Name = tag.Name,
            CategoryId = tag.CategoryId,
            MinimumStockLevel = tag.MinimumStockLevel,
        };
        await PopulateLookupsAsync(model);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, TagFormViewModel model)
    {
        if (!ModelState.IsValid)
        {
            await PopulateLookupsAsync(model);
            return View(model);
        }

        try
        {
            await tagService.UpdateAsync(id, new UpdateTagRequest(model.Name, model.CategoryId ?? 0, model.MinimumStockLevel));
            TempData["Success"] = "تم تحديث الوسم بنجاح.";
            return RedirectToAction(nameof(Index));
        }
        catch (Exception ex) when (ex is InvalidOperationException or KeyNotFoundException)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            await PopulateLookupsAsync(model);
            return View(model);
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleStatus(int id, EntityStatus currentStatus)
    {
        var newStatus = currentStatus == EntityStatus.Active ? EntityStatus.Inactive : EntityStatus.Active;
        await tagService.SetStatusAsync(id, newStatus);
        TempData["Success"] = "تم تحديث حالة الوسم.";
        return RedirectToAction(nameof(Index));
    }

    private async Task PopulateLookupsAsync(TagFormViewModel model)
    {
        model.Categories = await categoryService.GetAllAsync(includeInactive: true);
    }
}
