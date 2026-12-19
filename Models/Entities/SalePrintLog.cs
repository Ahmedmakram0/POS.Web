namespace POS.Web.Models.Entities;

/// <summary>
/// Records each time a sale receipt is printed (or sent to the print dialog), so reprints can be
/// identified on the receipt and traced back to the user who printed them.
/// </summary>
public class SalePrintLog
{
    public int Id { get; set; }

    public int SaleId { get; set; }
    public Sale? Sale { get; set; }

    public string PrintedByUserId { get; set; } = string.Empty;
    public string PrintedByName { get; set; } = string.Empty;

    public bool IsReprint { get; set; }
    public DateTime PrintedAtUtc { get; set; } = DateTime.UtcNow;
}
