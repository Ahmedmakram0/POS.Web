using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using POS.Web.Authorization;
using POS.Web.Data;
using POS.Web.Models.Identity;
using POS.Web.Services.Audit;
using POS.Web.Services.Common;
using POS.Web.ViewModels;
using System.Text.Json;

namespace POS.Web.Controllers;

[Authorize(Roles = "SuperAdmin,Admin")]
public class UsersController(
    UserManager<ApplicationUser> userManager,
    RoleManager<IdentityRole> roleManager,
    IAuditService audit) : Controller
{
    public async Task<IActionResult> Index(int page = 1)
    {
        var paged = await userManager.Users.OrderBy(u => u.FullName).ToPagedAsync(page);
        var items = new List<UserListItemDto>(paged.Items.Count);
        foreach (var user in paged.Items)
        {
            var roles = await userManager.GetRolesAsync(user);
            items.Add(new UserListItemDto(user.Id, user.FullName, user.Email, string.Join(", ", roles), user.IsSuspended));
        }
        return View(new PagedResult<UserListItemDto>(items, paged.Page, paged.PageSize, paged.TotalCount));
    }

    [HttpGet]
    public IActionResult Create() => View(new UserCreateViewModel { AvailableRoles = SeedData.Roles.ToList(), AvailablePages = PageAccess.Pages });

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(UserCreateViewModel model)
    {
        model.AvailableRoles = SeedData.Roles.ToList();
        model.AvailablePages = PageAccess.Pages;
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = new ApplicationUser
        {
            UserName = model.Email,
            Email = model.Email,
            EmailConfirmed = true,
            FullName = model.FullName,
            MaxDiscountPercent = model.MaxDiscountPercent,
            CanDiscountToMinimumPrice = model.CanDiscountToMinimumPrice,
            CanOverrideMinimumPrice = model.CanOverrideMinimumPrice,
            AllowedPages = PageAccess.Serialize(model.AllowedPages),
        };

        var result = await userManager.CreateAsync(user, model.Password);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }
            return View(model);
        }

        if (await roleManager.RoleExistsAsync(model.Role))
        {
            await userManager.AddToRoleAsync(user, model.Role);
        }

        await audit.LogAsync(
            this.GetCurrentUserId(), "UserCreated", nameof(ApplicationUser), user.Id,
            newValue: JsonSerializer.Serialize(new
            {
                user.FullName, user.Email, Role = model.Role, user.MaxDiscountPercent, user.CanDiscountToMinimumPrice,
                user.CanOverrideMinimumPrice, AllowedPages = PageAccess.Parse(user.AllowedPages),
            }));

        TempData["Success"] = "تم إضافة المستخدم بنجاح.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(string id)
    {
        var user = await userManager.FindByIdAsync(id);
        if (user is null)
        {
            return NotFound();
        }

        var roles = await userManager.GetRolesAsync(user);
        return View(new UserEditViewModel
        {
            Id = user.Id,
            FullName = user.FullName,
            Email = user.Email ?? string.Empty,
            Role = roles.FirstOrDefault() ?? "Cashier",
            MaxDiscountPercent = user.MaxDiscountPercent,
            CanDiscountToMinimumPrice = user.CanDiscountToMinimumPrice,
            CanOverrideMinimumPrice = user.CanOverrideMinimumPrice,
            AllowedPages = PageAccess.Parse(user.AllowedPages),
            AvailableRoles = SeedData.Roles.ToList(),
            AvailablePages = PageAccess.Pages,
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(string id, UserEditViewModel model)
    {
        model.AvailableRoles = SeedData.Roles.ToList();
        model.AvailablePages = PageAccess.Pages;
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = await userManager.FindByIdAsync(id);
        if (user is null)
        {
            return NotFound();
        }

        var previousRoles = await userManager.GetRolesAsync(user);
        var oldValues = JsonSerializer.Serialize(new
        {
            user.FullName, user.Email, Roles = previousRoles, user.MaxDiscountPercent, user.CanDiscountToMinimumPrice,
            user.CanOverrideMinimumPrice, AllowedPages = PageAccess.Parse(user.AllowedPages),
        });

        user.FullName = model.FullName;
        user.MaxDiscountPercent = model.MaxDiscountPercent;
        user.CanDiscountToMinimumPrice = model.CanDiscountToMinimumPrice;
        user.CanOverrideMinimumPrice = model.CanOverrideMinimumPrice;
        user.AllowedPages = PageAccess.Serialize(model.AllowedPages);
        await userManager.UpdateAsync(user);

        var currentRoles = previousRoles;
        if (!currentRoles.Contains(model.Role))
        {
            await userManager.RemoveFromRolesAsync(user, currentRoles);
            if (await roleManager.RoleExistsAsync(model.Role))
            {
                await userManager.AddToRoleAsync(user, model.Role);
            }
        }

        await audit.LogAsync(
            this.GetCurrentUserId(), "UserUpdated", nameof(ApplicationUser), user.Id,
            oldValue: oldValues,
            newValue: JsonSerializer.Serialize(new
            {
                user.FullName,
                user.Email,
                Role = model.Role,
                user.MaxDiscountPercent,
                user.CanDiscountToMinimumPrice,
                user.CanOverrideMinimumPrice,
                AllowedPages = PageAccess.Parse(user.AllowedPages),
            }));

        TempData["Success"] = "تم تحديث بيانات المستخدم.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleSuspend(string id)
    {
        var user = await userManager.FindByIdAsync(id);
        if (user is null)
        {
            return NotFound();
        }

        var wasSuspended = user.IsSuspended;
        user.IsSuspended = !user.IsSuspended;
        await userManager.UpdateAsync(user);

        await audit.LogAsync(
            this.GetCurrentUserId(), user.IsSuspended ? "UserSuspended" : "UserReactivated", nameof(ApplicationUser), user.Id,
            oldValue: JsonSerializer.Serialize(new { IsSuspended = wasSuspended }),
            newValue: JsonSerializer.Serialize(new { user.IsSuspended }));

        TempData["Success"] = "تم تحديث حالة المستخدم.";
        return RedirectToAction(nameof(Index));
    }
}
