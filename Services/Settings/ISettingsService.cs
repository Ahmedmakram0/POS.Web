using Microsoft.AspNetCore.Http;
using POS.Web.Models.Entities;
using POS.Web.Models.Enums;

namespace POS.Web.Services.Settings;

public interface ISettingsService
{
    Task<SystemSettings> GetSystemSettingsAsync();
    Task<ReceiptSettings> GetReceiptSettingsAsync();
    Task<DiscountSettings> GetDiscountSettingsAsync();

    Task SaveSystemSettingsAsync(SystemSettings model);

    /// <summary>Saves receipt settings; when logoFile is provided, uploads it to wwwroot/uploads and deletes the previous logo.</summary>
    /// <returns>An error message if the logo file was rejected, otherwise null.</returns>
    Task<string?> SaveReceiptSettingsAsync(ReceiptSettings model, IFormFile? logoFile);

    Task SaveDiscountSettingsAsync(DiscountSettings model);

    Task<List<PaperLayout>> GetPaperLayoutsAsync(PaperLayoutType? documentType = null);
    Task<PaperLayout?> GetPaperLayoutAsync(int id);
    Task<PaperLayout> GetDefaultPaperLayoutAsync(PaperLayoutType documentType);

    /// <summary>Creates or updates a paper layout. Returns the layout id, or an error message when validation fails.</summary>
    Task<(int Id, string? Error)> SavePaperLayoutAsync(PaperLayout model);

    Task<string?> SetDefaultPaperLayoutAsync(int id);
    Task<string?> DeletePaperLayoutAsync(int id);

    /// <summary>Returns the global printed-parts configuration for a document type, in print order.</summary>
    Task<List<PrintPartSelection>> GetPrintPartsAsync(PaperLayoutType documentType);

    /// <summary>Validates and saves the global printed-parts configuration from a JSON array.</summary>
    Task<string?> SavePrintPartsAsync(PaperLayoutType documentType, string partsJson);

    /// <summary>Restores all parts visible in the default order for the document type.</summary>
    Task<string?> ResetPrintPartsAsync(PaperLayoutType documentType);
}
