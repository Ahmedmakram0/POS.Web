namespace POS.Web.Services.Common;

/// <summary>
/// Validates barcodes before they are stored or rendered with CODE128/JsBarcode.
/// Restricting input to printable ASCII avoids browser/encoder failures and keeps labels scannable.
/// </summary>
public static class BarcodeValidator
{
    public const int MaxLength = 64;

    public static bool TryValidate(string? barcode, out string? error)
    {
        error = null;

        if (string.IsNullOrWhiteSpace(barcode))
        {
            error = "الباركود مطلوب.";
            return false;
        }

        var trimmed = barcode.Trim();
        if (trimmed.Length > MaxLength)
        {
            error = $"الباركود أطول من الحد المسموح ({MaxLength} حرفاً).";
            return false;
        }

        foreach (var ch in trimmed)
        {
            var allowed = (ch >= 'A' && ch <= 'Z')
                || (ch >= 'a' && ch <= 'z')
                || (ch >= '0' && ch <= '9')
                || ch is '-' or '_' or '.' or '/';
            if (!allowed)
            {
                error = "الباركود يجب أن يحتوي على أحرف إنجليزية أو أرقام أو الرموز (- _ . /) فقط.";
                return false;
            }
        }

        return true;
    }
}
