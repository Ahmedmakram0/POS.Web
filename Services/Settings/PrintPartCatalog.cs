using POS.Web.Models.Enums;

namespace POS.Web.Services.Settings;

public record PrintPartDefinition(string Key, string Label, bool IsRequired);

public record PrintPartSelection(string Key, bool Visible);

/// <summary>
/// Defines the printable blocks for each document type, their default order, and the
/// mandatory blocks that must always remain visible.
/// </summary>
public static class PrintPartCatalog
{
    private static readonly IReadOnlyList<PrintPartDefinition> ReceiptParts =
    [
        new("banners", "شريط إعادة الطباعة والإلغاء", false),
        new("logo", "شعار المتجر", false),
        new("store", "بيانات المتجر (الاسم، العنوان، الهاتف)", false),
        new("tax", "البيانات الضريبية", false),
        new("title", "عنوان الفاتورة", false),
        new("meta", "بيانات الفاتورة (الرقم، التاريخ، الكاشير)", false),
        new("customer", "العميل", false),
        new("items", "جدول الأصناف", true),
        new("totals", "الإجمالي الفرعي والخصم والإجمالي", true),
        new("payments", "المدفوعات والآجل والباقي", false),
        new("footer", "رسالة الختام", false),
    ];

    private static readonly IReadOnlyList<PrintPartDefinition> LabelParts =
    [
        new("name", "اسم المنتج", false),
        new("barcode", "الباركود", true),
        new("price", "السعر", false),
    ];

    public static IReadOnlyList<PrintPartDefinition> GetDefinitions(PaperLayoutType documentType) =>
        documentType == PaperLayoutType.Label ? LabelParts : ReceiptParts;

    public static List<PrintPartSelection> DefaultSelection(PaperLayoutType documentType) =>
        GetDefinitions(documentType).Select(p => new PrintPartSelection(p.Key, true)).ToList();

    /// <summary>
    /// Returns the saved configuration in its canonical shape: known keys only, no duplicates,
    /// posted order preserved, missing keys appended visible, and mandatory parts forced visible.
    /// </summary>
    public static List<PrintPartSelection> Normalize(PaperLayoutType documentType, IEnumerable<PrintPartSelection>? selections)
    {
        var definitions = GetDefinitions(documentType);
        var requiredKeys = definitions.Where(d => d.IsRequired).Select(d => d.Key).ToHashSet(StringComparer.Ordinal);
        var knownKeys = definitions.Select(d => d.Key).ToHashSet(StringComparer.Ordinal);
        var result = new List<PrintPartSelection>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        if (selections is not null)
        {
            foreach (var item in selections)
            {
                if (string.IsNullOrWhiteSpace(item.Key) || !knownKeys.Contains(item.Key) || !seen.Add(item.Key))
                {
                    continue;
                }

                result.Add(new PrintPartSelection(item.Key, requiredKeys.Contains(item.Key) || item.Visible));
            }
        }

        foreach (var definition in definitions)
        {
            if (seen.Add(definition.Key))
            {
                result.Add(new PrintPartSelection(definition.Key, true));
            }
        }

        return result;
    }
}
