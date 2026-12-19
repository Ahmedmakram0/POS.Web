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

    public PaperOrientation Orientation { get; set; } = PaperOrientation.Portrait;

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

    /// <summary>Landscape swaps the physical width/height; for continuous-height receipts it has no effect.</summary>
    public bool IsLandscapeEffective => Orientation == PaperOrientation.Landscape && HeightMm.HasValue;

    public decimal EffectiveWidthMm => IsLandscapeEffective ? HeightMm!.Value : WidthMm;

    public decimal? EffectiveHeightMm => IsLandscapeEffective ? WidthMm : HeightMm;

    public decimal ContentWidthMm => Math.Max(0m, EffectiveWidthMm - MarginLeftMm - MarginRightMm);

    public decimal ContentHeightMm => EffectiveHeightMm.HasValue ? Math.Max(0m, EffectiveHeightMm.Value - MarginTopMm - MarginBottomMm) : 0m;
}
