namespace POS.Web.Models.Entities;

/// <summary>
/// Per-day sequence counter used to allocate invoice numbers atomically.
/// Key format: "{Prefix}-{yyyyMMdd}" (e.g. "S-20261218", "P-20261218").
/// </summary>
public class DocumentSequence
{
    public string Key { get; set; } = string.Empty;
    public int NextValue { get; set; }
}
