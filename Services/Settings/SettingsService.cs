using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using POS.Web.Data;
using POS.Web.Models.Entities;
using POS.Web.Models.Enums;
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
    private static readonly JsonSerializerOptions PrintPartsJsonOptions = new() { PropertyNameCaseInsensitive = true };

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
            settings.ReceiptTitle, settings.TaxInfo, settings.FooterMessage, settings.ReceiptWidthMm, settings.LogoUrl, settings.AutoPrintReceipt,
        });
        settings.ReceiptTitle = model.ReceiptTitle;
        settings.TaxInfo = model.TaxInfo;
        settings.FooterMessage = model.FooterMessage;
        settings.ReceiptWidthMm = model.ReceiptWidthMm is 58 or 80 ? model.ReceiptWidthMm : 80;
        settings.AutoPrintReceipt = model.AutoPrintReceipt;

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
                settings.ReceiptTitle, settings.TaxInfo, settings.FooterMessage, settings.ReceiptWidthMm, settings.LogoUrl, settings.AutoPrintReceipt,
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

    public async Task<List<PaperLayout>> GetPaperLayoutsAsync(PaperLayoutType? documentType = null)
    {
        await EnsureDefaultPaperLayoutsAsync();
        var query = db.PaperLayouts.AsNoTracking().AsQueryable();
        if (documentType.HasValue)
        {
            query = query.Where(p => p.DocumentType == documentType.Value);
        }

        return await query
            .OrderByDescending(p => p.IsDefault)
            .ThenBy(p => p.DocumentType)
            .ThenBy(p => p.WidthMm)
            .ThenBy(p => p.Name)
            .ToListAsync();
    }

    public async Task<PaperLayout?> GetPaperLayoutAsync(int id) =>
        await db.PaperLayouts.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id);

    public async Task<PaperLayout> GetDefaultPaperLayoutAsync(PaperLayoutType documentType)
    {
        await EnsureDefaultPaperLayoutsAsync();
        var layout = await db.PaperLayouts.AsNoTracking()
            .Where(p => p.DocumentType == documentType)
            .OrderByDescending(p => p.IsDefault)
            .ThenBy(p => p.Id)
            .FirstOrDefaultAsync();

        // EnsureDefaultPaperLayoutsAsync seeds both document types, so this fallback is defensive only.
        return layout ?? throw new InvalidOperationException("لا يوجد إعداد ورق متاح لهذا النوع.");
    }

    public async Task<(int Id, string? Error)> SavePaperLayoutAsync(PaperLayout model)
    {
        var error = ValidatePaperLayout(model);
        if (error is not null)
        {
            return (0, error);
        }

        await EnsureDefaultPaperLayoutsAsync();

        var entity = model.Id == 0 ? null : await db.PaperLayouts.FirstOrDefaultAsync(p => p.Id == model.Id);
        if (model.Id != 0 && entity is null)
        {
            return (0, "إعداد الورق المطلوب غير موجود.");
        }

        var existingCount = await db.PaperLayouts.CountAsync(p => p.DocumentType == model.DocumentType);
        var oldValues = entity is null ? null : JsonSerializer.Serialize(PaperLayoutAuditValues(entity));
        var isNew = entity is null;
        var wasDefault = entity?.IsDefault ?? false;

        if (entity is null)
        {
            entity = new PaperLayout { CreatedAt = DateTime.UtcNow };
            db.PaperLayouts.Add(entity);
        }

        entity.Name = model.Name.Trim();
        entity.DocumentType = model.DocumentType;
        entity.Orientation = model.Orientation;
        entity.WidthMm = model.WidthMm;
        entity.HeightMm = model.DocumentType == PaperLayoutType.Label ? model.HeightMm : null;
        entity.MarginTopMm = model.MarginTopMm;
        entity.MarginBottomMm = model.MarginBottomMm;
        entity.MarginLeftMm = model.MarginLeftMm;
        entity.MarginRightMm = model.MarginRightMm;
        entity.UpdatedAt = DateTime.UtcNow;

        var existingOfType = await db.PaperLayouts
            .Where(p => p.DocumentType == model.DocumentType && p.Id != entity.Id)
            .ToListAsync();

        var mustBeDefault = isNew ? (existingCount == 0 || model.IsDefault) : (wasDefault || model.IsDefault);
        entity.IsDefault = mustBeDefault;
        if (mustBeDefault)
        {
            foreach (var other in existingOfType)
            {
                other.IsDefault = false;
            }
        }

        await db.SaveChangesAsync();

        await audit.LogAsync(
            CurrentUserId, isNew ? "PaperLayoutCreated" : "PaperLayoutUpdated", nameof(PaperLayout), entity.Id.ToString(),
            oldValue: oldValues,
            newValue: JsonSerializer.Serialize(PaperLayoutAuditValues(entity)));

        return (entity.Id, null);
    }

    public async Task<string?> SetDefaultPaperLayoutAsync(int id)
    {
        var layout = await db.PaperLayouts.FirstOrDefaultAsync(p => p.Id == id);
        if (layout is null)
        {
            return "إعداد الورق المطلوب غير موجود.";
        }

        var others = await db.PaperLayouts
            .Where(p => p.DocumentType == layout.DocumentType && p.Id != id)
            .ToListAsync();
        foreach (var other in others)
        {
            other.IsDefault = false;
        }

        layout.IsDefault = true;
        layout.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();

        await audit.LogAsync(
            CurrentUserId, "PaperLayoutSetDefault", nameof(PaperLayout), layout.Id.ToString(),
            newValue: JsonSerializer.Serialize(new { layout.Name, layout.DocumentType }));
        return null;
    }

    public async Task<string?> DeletePaperLayoutAsync(int id)
    {
        var layout = await db.PaperLayouts.FirstOrDefaultAsync(p => p.Id == id);
        if (layout is null)
        {
            return "إعداد الورق المطلوب غير موجود.";
        }

        var countOfType = await db.PaperLayouts.CountAsync(p => p.DocumentType == layout.DocumentType);
        if (countOfType <= 1)
        {
            return "لا يمكن حذف آخر إعداد ورق لهذا النوع.";
        }

        if (layout.IsDefault && countOfType > 1)
        {
            return "لا يمكن حذف الإعداد الافتراضي. اجعل إعداداً آخر افتراضياً أولاً.";
        }

        var values = JsonSerializer.Serialize(PaperLayoutAuditValues(layout));
        db.PaperLayouts.Remove(layout);
        await db.SaveChangesAsync();

        await audit.LogAsync(
            CurrentUserId, "PaperLayoutDeleted", nameof(PaperLayout), id.ToString(),
            oldValue: values);
        return null;
    }

    public async Task<List<PrintPartSelection>> GetPrintPartsAsync(PaperLayoutType documentType)
    {
        if (!Enum.IsDefined(documentType))
        {
            return [];
        }

        var setting = await db.PrintPartSettings.AsNoTracking()
            .FirstOrDefaultAsync(p => p.DocumentType == documentType);
        if (setting is null || string.IsNullOrWhiteSpace(setting.PartsJson))
        {
            return PrintPartCatalog.DefaultSelection(documentType);
        }

        try
        {
            var parsed = JsonSerializer.Deserialize<List<PrintPartSelection>>(setting.PartsJson, PrintPartsJsonOptions);
            return PrintPartCatalog.Normalize(documentType, parsed);
        }
        catch (JsonException)
        {
            return PrintPartCatalog.DefaultSelection(documentType);
        }
    }

    public async Task<string?> SavePrintPartsAsync(PaperLayoutType documentType, string partsJson)
    {
        if (!Enum.IsDefined(documentType))
        {
            return "نوع المستند غير صحيح.";
        }

        List<PrintPartSelection>? parsed;
        try
        {
            parsed = string.IsNullOrWhiteSpace(partsJson)
                ? null
                : JsonSerializer.Deserialize<List<PrintPartSelection>>(partsJson, PrintPartsJsonOptions);
        }
        catch (JsonException)
        {
            return "بيانات أجزاء الطباعة غير صحيحة.";
        }

        if (parsed is null)
        {
            return "بيانات أجزاء الطباعة غير صحيحة.";
        }

        var normalized = PrintPartCatalog.Normalize(documentType, parsed);
        var entity = await db.PrintPartSettings.FirstOrDefaultAsync(p => p.DocumentType == documentType);
        var oldValues = entity?.PartsJson ?? JsonSerializer.Serialize(PrintPartCatalog.DefaultSelection(documentType));

        if (entity is null)
        {
            entity = new PrintPartSetting { DocumentType = documentType };
            db.PrintPartSettings.Add(entity);
        }

        entity.PartsJson = JsonSerializer.Serialize(normalized);
        entity.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();

        await audit.LogAsync(
            CurrentUserId, "PrintPartsUpdated", nameof(PrintPartSetting), documentType.ToString(),
            oldValue: oldValues,
            newValue: entity.PartsJson);
        return null;
    }

    public Task<string?> ResetPrintPartsAsync(PaperLayoutType documentType)
    {
        if (!Enum.IsDefined(documentType))
        {
            return Task.FromResult<string?>("نوع المستند غير صحيح.");
        }

        var defaults = PrintPartCatalog.DefaultSelection(documentType);
        return SavePrintPartsAsync(documentType, JsonSerializer.Serialize(defaults));
    }

    private static string? ValidatePaperLayout(PaperLayout model)
    {
        if (string.IsNullOrWhiteSpace(model.Name))
        {
            return "اسم إعداد الورق مطلوب.";
        }

        if (model.Name.Trim().Length > 100)
        {
            return "اسم إعداد الورق أطول من 100 حرف.";
        }

        if (!Enum.IsDefined(model.DocumentType))
        {
            return "نوع المستند غير صحيح.";
        }

        if (!Enum.IsDefined(model.Orientation))
        {
            return "اتجاه الورق غير صحيح.";
        }

        if (model.WidthMm < 10m || model.WidthMm > 300m)
        {
            return "العرض يجب أن يكون بين 10 و 300 مم.";
        }

        if (model.DocumentType == PaperLayoutType.Label)
        {
            if (!model.HeightMm.HasValue || model.HeightMm < 5m || model.HeightMm > 300m)
            {
                return "طول الملصق مطلوب ويجب أن يكون بين 5 و 300 مم.";
            }
        }
        else if (model.HeightMm.HasValue && (model.HeightMm < 10m || model.HeightMm > 2000m))
        {
            return "الطول يجب أن يكون بين 10 و 2000 مم أو يُترك فارغاً للطول التلقائي.";
        }

        var margins = new[] { model.MarginTopMm, model.MarginBottomMm, model.MarginLeftMm, model.MarginRightMm };
        if (margins.Any(m => m < 0m || m > 50m))
        {
            return "الهوامش يجب أن تكون بين 0 و 50 مم.";
        }

        if (model.EffectiveWidthMm - model.MarginLeftMm - model.MarginRightMm < 5m)
        {
            return "عرض منطقة الطباعة (العرض بعد خصم الهوامش الجانبية) يجب أن يكون 5 مم على الأقل.";
        }

        if (model.EffectiveHeightMm.HasValue && model.EffectiveHeightMm.Value - model.MarginTopMm - model.MarginBottomMm < 5m)
        {
            return "طول منطقة الطباعة (الطول بعد خصم الهوامش) يجب أن يكون 5 مم على الأقل.";
        }

        return null;
    }

    private static object PaperLayoutAuditValues(PaperLayout p) => new
    {
        p.Name, p.DocumentType, p.Orientation, p.WidthMm, p.HeightMm, p.MarginTopMm, p.MarginBottomMm, p.MarginLeftMm, p.MarginRightMm, p.IsDefault,
    };

    private async Task EnsureDefaultPaperLayoutsAsync()
    {
        if (await db.PaperLayouts.AnyAsync())
        {
            return;
        }

        var now = DateTime.UtcNow;
        db.PaperLayouts.AddRange(
            new PaperLayout
            {
                Name = "فاتورة حرارية 80 مم", DocumentType = PaperLayoutType.Receipt, Orientation = PaperOrientation.Portrait, WidthMm = 80m, HeightMm = null,
                MarginTopMm = 2m, MarginBottomMm = 2m, MarginLeftMm = 2m, MarginRightMm = 2m, IsDefault = true,
                CreatedAt = now, UpdatedAt = now,
            },
            new PaperLayout
            {
                Name = "فاتورة حرارية 58 مم", DocumentType = PaperLayoutType.Receipt, Orientation = PaperOrientation.Portrait, WidthMm = 58m, HeightMm = null,
                MarginTopMm = 2m, MarginBottomMm = 2m, MarginLeftMm = 2m, MarginRightMm = 2m, IsDefault = false,
                CreatedAt = now, UpdatedAt = now,
            },
            new PaperLayout
            {
                Name = "ملصق 25×38 مم", DocumentType = PaperLayoutType.Label, Orientation = PaperOrientation.Portrait, WidthMm = 25m, HeightMm = 38m,
                MarginTopMm = 1m, MarginBottomMm = 1m, MarginLeftMm = 1m, MarginRightMm = 1m, IsDefault = true,
                CreatedAt = now, UpdatedAt = now,
            });
        await db.SaveChangesAsync();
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
