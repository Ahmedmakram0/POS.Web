using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using POS.Web.Models.Entities;
using POS.Web.Models.Enums;
using POS.Web.Models.Identity;

namespace POS.Web.Data;

public static class SeedData
{
    public static readonly string[] Roles = { "SuperAdmin", "Admin", "Cashier" };

    public static async Task InitializeAsync(IServiceProvider services)
    {
        var db = services.GetRequiredService<ApplicationDbContext>();
        var configuration = services.GetRequiredService<IConfiguration>();
        var environment = services.GetRequiredService<IWebHostEnvironment>();

        // Migrations are an explicit release step in production; allow auto-migrate in
        // development (or when Database:MigrateOnStartup is explicitly true).
        var migrateOnStartup = configuration.GetValue<bool?>("Database:MigrateOnStartup")
            ?? environment.IsDevelopment();
        if (migrateOnStartup)
        {
            await db.Database.MigrateAsync();
        }

        var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var role in Roles)
        {
            if (!await roleManager.RoleExistsAsync(role))
                await roleManager.CreateAsync(new IdentityRole(role));
        }

        var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
        // Override via Seed:SuperAdminEmail / Seed:SuperAdminPassword (appsettings or user-secrets)
        // for anything beyond local development -- these defaults are not meant for production.
        var superAdminEmail = configuration["Seed:SuperAdminEmail"] ?? "admin@pos.local";
        var superAdminPassword = configuration["Seed:SuperAdminPassword"] ?? "Admin@12345";
        if (await userManager.FindByEmailAsync(superAdminEmail) is null)
        {
            var superAdmin = new ApplicationUser
            {
                UserName = superAdminEmail,
                Email = superAdminEmail,
                EmailConfirmed = true,
                FullName = "مدير النظام",
                CanOverrideMinimumPrice = true,
                CanDiscountToMinimumPrice = true,
                MaxDiscountPercent = 100
            };

            var result = await userManager.CreateAsync(superAdmin, superAdminPassword);
            if (result.Succeeded)
                await userManager.AddToRoleAsync(superAdmin, "SuperAdmin");
        }

        if (!await db.FinancialAccounts.AnyAsync())
        {
            db.FinancialAccounts.AddRange(
                Services.Financial.FinancialAccountService.DefaultNames
                    .Select(kv => new FinancialAccount { Type = kv.Key, Name = kv.Value }));
        }

        if (!await db.SystemSettings.AnyAsync())
            db.SystemSettings.Add(new SystemSettings());

        if (!await db.ReceiptSettings.AnyAsync())
            db.ReceiptSettings.Add(new ReceiptSettings());

        if (!await db.DiscountSettings.AnyAsync())
            db.DiscountSettings.Add(new DiscountSettings());

        await db.SaveChangesAsync();
    }
}
