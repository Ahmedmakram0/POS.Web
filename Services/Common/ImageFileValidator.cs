using Microsoft.AspNetCore.Http;

namespace POS.Web.Services.Common;

/// <summary>
/// Server-side validation for uploaded images: extension allowlist, size cap, and magic-byte
/// signature check so a renamed file can't bypass the allowlist. SVG is intentionally rejected
/// because it can carry script (stored XSS).
/// </summary>
public static class ImageFileValidator
{
    public const long MaxSizeBytes = 5 * 1024 * 1024;

    private static readonly string[] AllowedExtensions = [".png", ".jpg", ".jpeg", ".webp"];

    public static bool TryValidate(IFormFile file, out string? error)
    {
        error = null;

        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!AllowedExtensions.Contains(extension))
        {
            error = "صيغة الصورة غير مدعومة. الصيغ المسموحة: PNG, JPG, WEBP.";
            return false;
        }

        if (file.Length <= 0)
        {
            error = "ملف الصورة فارغ.";
            return false;
        }

        if (file.Length > MaxSizeBytes)
        {
            error = "حجم الصورة يتجاوز الحد المسموح (5 ميجابايت).";
            return false;
        }

        try
        {
            using var stream = file.OpenReadStream();
            if (!HasValidSignature(stream, extension))
            {
                error = "محتوى الملف لا يطابق صيغة الصورة.";
                return false;
            }
        }
        catch (IOException)
        {
            error = "تعذر قراءة ملف الصورة.";
            return false;
        }

        return true;
    }

    public static bool HasValidSignature(Stream stream, string extension)
    {
        Span<byte> header = stackalloc byte[12];
        var read = stream.Read(header);
        if (stream.CanSeek)
        {
            stream.Position = 0;
        }

        return extension switch
        {
            ".png" => read >= 8 && header[..8].SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }),
            ".jpg" or ".jpeg" => read >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF,
            ".webp" => read >= 12 && header[..4].SequenceEqual("RIFF"u8) && header[8..12].SequenceEqual("WEBP"u8),
            _ => false,
        };
    }
}
