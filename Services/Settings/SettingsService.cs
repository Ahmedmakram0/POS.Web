using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using POS.Web.Data;
using POS.Web.Models.Entities;
using POS.Web.Services.Audit;
using POS.Web.Services.Common;
using System.Security.Claims;
using System.Text.Json;

namespace POS.Web.Services.Settings;

public class SettingsService(
    ApplicationDbContext db,
    IWebHostEnvironment env,
    IAuditService audit,
    IHttpContextAccessor httpContextAccessor) : ISettingsService
{
    private string CurrentUserId => httpContextAccessor.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "system";

    public Task<SystemSettings> GetSystemSettingsAsync() => GetOrCreateAsync(db.SystemSettings);
    public Task<ReceiptSettings> GetReceiptSettingsAsync() => GetOrCreateAsync(db.ReceiptSettings);
    public Task<DiscountSettings> GetDiscountSettingsAsync() => GetOrCreateAsync(db.DiscountSettings);

    public async Task SaveSystemSettingsAsync(SystemSettings model)
    {
        var settings = await GetSystemSettingsAsync();
        var oldValues = JsonSerializer.Serialize(new
        {
            settings.StoreName, settings.StoreAddress, settings.StorePhone, settings.Currency, settings.DefaultLowStockThreshold,
        });
        settings.StoreName = model.StoreName;
        settings.StoreAddress = model.StoreAddress;
        settings.StorePhone = model.StorePhone;
        settings.Currency = model.Currency;
        settings.DefaultLowStockThreshold = model.DefaultLowStockThreshold;
        await db.SaveChangesAsync();

        await audit.LogAsync(
            CurrentUserId, "SystemSettingsUpdated", nameof(SystemSettings), settings.Id.ToString(),
            oldValue: oldValues,
            newValue: JsonSerializer.Serialize(new
            {
                settings.StoreName, settings.StoreAddress, settings.StorePhone, settings.Currency, settings.DefaultLowStockThreshold,
            }));
    }

    public async Task<string?> SaveReceiptSettingsAsync(ReceiptSettings model, IFormFile? logoFile)
    {
        var settings = await GetReceiptSettingsAsync();
        var oldValues = JsonSerializer.Serialize(new
        {
            settings.ReceiptTitle, settings.TaxInfo, settings.FooterMessage, settings.ReceiptWidthMm, settings.LogoUrl,
        });
        settings.ReceiptTitle = model.ReceiptTitle;
        settings.TaxInfo = model.TaxInfo;
        settings.FooterMessage = model.FooterMessage;
        settings.ReceiptWidthMm = model.ReceiptWidthMm is 58 or 80 ? model.ReceiptWidthMm : 80;

        if (logoFile is { Length: > 0 })
        {
            if (!ImageFileValidator.TryValidate(logoFile, out var error))
            {
                return error;
            }

            var extension = Path.GetExtension(logoFile.FileName).ToLowerInvariant();

            var uploadsDir = Path.Combine(env.WebRootPath, "uploads");
            Directory.CreateDirectory(uploadsDir);

            if (!string.IsNullOrEmpty(settings.LogoUrl))
            {
                var oldPath = Path.Combine(env.WebRootPath, settings.LogoUrl.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
                if (File.Exists(oldPath))
                {
                    File.Delete(oldPath);
                }
            }

            var fileName = $"logo-{Guid.NewGuid():N}{extension}";
            await using (var stream = File.Create(Path.Combine(uploadsDir, fileName)))
            {
                await logoFile.CopyToAsync(stream);
            }

            settings.LogoUrl = $"/uploads/{fileName}";
        }

        await db.SaveChangesAsync();

        await audit.LogAsync(
            CurrentUserId, "ReceiptSettingsUpdated", nameof(ReceiptSettings), settings.Id.ToString(),
            oldValue: oldValues,
            newValue: JsonSerializer.Serialize(new
            {
                settings.ReceiptTitle, settings.TaxInfo, settings.FooterMessage, settings.ReceiptWidthMm, settings.LogoUrl,
            }));
        return null;
    }

    public async Task SaveDiscountSettingsAsync(DiscountSettings model)
    {
        var settings = await GetDiscountSettingsAsync();
        var oldValues = JsonSerializer.Serialize(new
        {
            settings.DefaultCashierMaxDiscountPercent, settings.RequireManagerApprovalAboveLimit,
        });
        settings.DefaultCashierMaxDiscountPercent = model.DefaultCashierMaxDiscountPercent;
        settings.RequireManagerApprovalAboveLimit = model.RequireManagerApprovalAboveLimit;
        await db.SaveChangesAsync();

        await audit.LogAsync(
            CurrentUserId, "DiscountSettingsUpdated", nameof(DiscountSettings), settings.Id.ToString(),
            oldValue: oldValues,
            newValue: JsonSerializer.Serialize(new
            {
                settings.DefaultCashierMaxDiscountPercent, settings.RequireManagerApprovalAboveLimit,
            }));
    }

    private async Task<T> GetOrCreateAsync<T>(DbSet<T> set) where T : class, new()
    {
        var entity = await set.FirstOrDefaultAsync();
        if (entity is not null)
        {
            return entity;
        }

        entity = new T();
        set.Add(entity);
        await db.SaveChangesAsync();
        return entity;
    }
}
