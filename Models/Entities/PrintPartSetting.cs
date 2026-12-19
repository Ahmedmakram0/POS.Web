using POS.Web.Models.Enums;

namespace POS.Web.Models.Entities;

/// <summary>
/// Global printed-parts configuration for one document type (invoice receipt or barcode label).
/// Parts are stored as an ordered JSON array of { key, visible }.
/// </summary>
public class PrintPartSetting
{
    public int Id { get; set; }

    public PaperLayoutType DocumentType { get; set; }

    public string PartsJson { get; set; } = "[]";

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
