namespace SmartWard.Services;

public record StoredMediaResult(string StoragePath, string SafeFileName, string ContentType, long SizeBytes, bool IsVideo);

public static class MediaUploadRules
{
    public const int MaxFilesPerComplaint = 3;
    public const long MaxImageBytes = 5L * 1024 * 1024; // 5 MB
    public const long MaxVideoBytes = 25L * 1024 * 1024; // 25 MB

    public static readonly HashSet<string> AllowedImageTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "image/jpeg",
        "image/png",
        "image/webp"
    };

    public static readonly HashSet<string> AllowedVideoTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "video/mp4",
        "video/webm"
    };

    public static readonly HashSet<string> AllowedImageExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".webp"
    };

    public static readonly HashSet<string> AllowedVideoExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".mp4", ".webm"
    };

    public static string NormalizeContentType(string fileName, string? contentType)
    {
        var ct = (contentType ?? string.Empty).Trim().ToLowerInvariant();
        if (ct is "image/jpg" or "image/pjpeg") return "image/jpeg";
        if (ct is "image/x-png") return "image/png";

        if (!string.IsNullOrEmpty(ct) && ct != "application/octet-stream")
            return ct;

        return Path.GetExtension(fileName).ToLowerInvariant() switch
        {
            ".jpg" or ".jpeg" => "image/jpeg",
            ".png" => "image/png",
            ".webp" => "image/webp",
            ".mp4" => "video/mp4",
            ".webm" => "video/webm",
            _ => ct
        };
    }

    public static (bool IsValid, bool IsVideo, string NormalizedType, string? Error) ValidateWithNormalizedType(string fileName, string? contentType, long sizeBytes)
    {
        var ext = Path.GetExtension(fileName).ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(ext))
            return (false, false, "", $"File '{fileName}' is missing a valid extension.");

        if (sizeBytes <= 0)
            return (false, false, "", $"File '{fileName}' is empty.");

        // Friendly guidance for common smartphone formats (iPhone HEIC/MOV)
        if (ext is ".heic" or ".heif")
            return (false, false, "", $"iPhone HEIC image '{fileName}' is not supported. Please choose JPG/PNG/WebP (or set Camera format to Most Compatible).");
        if (ext == ".mov")
            return (false, true, "", $"MOV video '{fileName}' is not supported yet. Please upload an MP4 or WebM video (max 25 MB).");

        var normalized = NormalizeContentType(fileName, contentType);

        if (AllowedImageExtensions.Contains(ext) && AllowedImageTypes.Contains(normalized))
        {
            if (sizeBytes > MaxImageBytes)
                return (false, false, normalized, $"Image '{fileName}' exceeds the 5 MB limit ({FormatSize(sizeBytes)}).");
            return (true, false, normalized, null);
        }

        if (AllowedVideoExtensions.Contains(ext) && AllowedVideoTypes.Contains(normalized))
        {
            if (sizeBytes > MaxVideoBytes)
                return (false, true, normalized, $"Video '{fileName}' exceeds the 25 MB limit ({FormatSize(sizeBytes)}).");
            return (true, true, normalized, null);
        }

        return (false, false, normalized, $"File '{fileName}' is not supported. Allowed: JPG, PNG, WebP (max 5 MB) and MP4, WebM (max 25 MB).");
    }

    public static (bool IsValid, bool IsVideo, string? Error) Validate(string fileName, string? contentType, long sizeBytes)
    {
        var (ok, isVideo, _, error) = ValidateWithNormalizedType(fileName, contentType, sizeBytes);
        return (ok, isVideo, error);
    }

    public static string FormatSize(long bytes)
    {
        if (bytes < 1024) return $"{bytes} B";
        if (bytes < 1024 * 1024) return $"{bytes / 1024.0:0.#} KB";
        return $"{bytes / (1024.0 * 1024.0):0.#} MB";
    }
}

public interface IMediaStorageService
{
    bool IsConfigured { get; }
    Task<StoredMediaResult> UploadAsync(int complaintId, string fileName, string contentType, long sizeBytes, Stream stream, CancellationToken ct = default);
    Task<string?> CreateSignedUrlAsync(string storagePath, int expiresInSeconds = 3600, CancellationToken ct = default);
    Task DeleteAsync(string storagePath, CancellationToken ct = default);
}
