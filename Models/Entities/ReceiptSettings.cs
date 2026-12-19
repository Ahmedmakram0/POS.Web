namespace POS.Web.Models.Entities;

// Singleton row (Id = 1) holding thermal receipt configuration.
public class ReceiptSettings
{
    public int Id { get; set; }

    public string? LogoUrl { get; set; }
    public string ReceiptTitle { get; set; } = "فاتورة بيع";
    public string? TaxInfo { get; set; }
    public string? FooterMessage { get; set; } = "شكراً لتعاملكم معنا";

    // Legacy column kept for database compatibility; paper width is now driven by PaperLayout.
    public int ReceiptWidthMm { get; set; } = 80;

    // When enabled, the receipt opened automatically after POS checkout prints without extra clicks.
    public bool AutoPrintReceipt { get; set; } = true;
}
