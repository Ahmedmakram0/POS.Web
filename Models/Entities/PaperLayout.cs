namespace POS.Web.Models.Entities;

using POS.Web.Models.Enums;

/// <summary>
/// Admin-managed print paper profile (thermal receipt roll or barcode label stock).
/// All dimensions are in millimetres and describe the physical paper/label, including margins.
/// </summary>
public class PaperLayout
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public PaperLayoutType DocumentType { get; set; } = PaperLayoutType.Receipt;

    public decimal WidthMm { get; set; }

    /// <summary>Null means continuous/auto height (thermal receipt rolls). Labels require a fixed height.</summary>
    public decimal? HeightMm { get; set; }

    public decimal MarginTopMm { get; set; }
    public decimal MarginBottomMm { get; set; }
    public decimal MarginLeftMm { get; set; }
    public decimal MarginRightMm { get; set; }

    /// <summary>Whether this layout is used when no specific layout is requested for its document type.</summary>
    public bool IsDefault { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public decimal ContentWidthMm => Math.Max(0m, WidthMm - MarginLeftMm - MarginRightMm);

    public decimal ContentHeightMm => HeightMm.HasValue ? Math.Max(0m, HeightMm.Value - MarginTopMm - MarginBottomMm) : 0m;
}
