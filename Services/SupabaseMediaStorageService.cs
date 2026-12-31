using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;

namespace SmartWard.Services;

public class SupabaseMediaStorageService(
    HttpClient httpClient,
    IOptions<SupabaseOptions> options,
    ILogger<SupabaseMediaStorageService> logger) : IMediaStorageService
{
    private readonly SupabaseOptions _options = options.Value;

    public bool IsConfigured => _options.IsStorageConfigured;

    public async Task<StoredMediaResult> UploadAsync(
        int complaintId,
        string fileName,
        string contentType,
        long sizeBytes,
        Stream stream,
        CancellationToken ct = default)
    {
        if (!IsConfigured)
        {
            throw new InvalidOperationException(
                "Supabase Storage is not configured. Set Supabase:Url and Supabase:SecretKey in User Secrets or environment variables.");
        }

        var (isValid, isVideo, normalizedType, error) = MediaUploadRules.ValidateWithNormalizedType(fileName, contentType, sizeBytes);
        if (!isValid)
            throw new InvalidOperationException(error ?? "Invalid file upload.");

        var safeFileName = SanitizeFileName(fileName);
        var uniqueName = $"{Guid.NewGuid():N}_{safeFileName}";
        var storagePath = $"complaints/{complaintId}/{uniqueName}";

        var baseUrl = _options.Url.TrimEnd('/');
        var requestUrl = $"{baseUrl}/storage/v1/object/{Uri.EscapeDataString(_options.Bucket)}/{EncodePath(storagePath)}";

        using var content = new StreamContent(stream);
        content.Headers.ContentType = new MediaTypeHeaderValue(normalizedType);

        using var request = new HttpRequestMessage(HttpMethod.Post, requestUrl)
        {
            Content = content
        };
        ApplyAuthHeaders(request);
        request.Headers.Add("x-upsert", "false");

        using var response = await httpClient.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(ct);
            logger.LogError("Supabase Storage upload failed ({Status}): {Body}", response.StatusCode, body);
            throw new InvalidOperationException($"Failed to upload '{fileName}' to Supabase Storage ({(int)response.StatusCode}).");
        }

        return new StoredMediaResult(storagePath, safeFileName, normalizedType, sizeBytes, isVideo);
    }

    public async Task<string?> CreateSignedUrlAsync(string storagePath, int expiresInSeconds = 3600, CancellationToken ct = default)
    {
        if (!IsConfigured || string.IsNullOrWhiteSpace(storagePath))
            return null;

        var baseUrl = _options.Url.TrimEnd('/');
        var requestUrl = $"{baseUrl}/storage/v1/object/sign/{Uri.EscapeDataString(_options.Bucket)}/{EncodePath(storagePath)}";

        using var request = new HttpRequestMessage(HttpMethod.Post, requestUrl)
        {
            Content = new StringContent(
                JsonSerializer.Serialize(new { expiresIn = expiresInSeconds }),
                Encoding.UTF8,
                "application/json")
        };
        ApplyAuthHeaders(request);

        using var response = await httpClient.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(ct);
            logger.LogWarning("Supabase signed URL failed ({Status}) for {Path}: {Body}", response.StatusCode, storagePath, body);
            return null;
        }

        await using var responseStream = await response.Content.ReadAsStreamAsync(ct);
        using var doc = await JsonDocument.ParseAsync(responseStream, cancellationToken: ct);
        if (doc.RootElement.TryGetProperty("signedURL", out var signedUrlProp))
        {
            var signedPath = signedUrlProp.GetString();
            if (!string.IsNullOrWhiteSpace(signedPath))
            {
                if (signedPath.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                    return signedPath;
                return $"{baseUrl}/storage/v1{signedPath}";
            }
        }

        return null;
    }

    public async Task DeleteAsync(string storagePath, CancellationToken ct = default)
    {
        if (!IsConfigured || string.IsNullOrWhiteSpace(storagePath))
            return;

        var baseUrl = _options.Url.TrimEnd('/');
        var requestUrl = $"{baseUrl}/storage/v1/object/{Uri.EscapeDataString(_options.Bucket)}";

        using var request = new HttpRequestMessage(HttpMethod.Delete, requestUrl)
        {
            Content = new StringContent(
                JsonSerializer.Serialize(new { prefixes = new[] { storagePath } }),
                Encoding.UTF8,
                "application/json")
        };
        ApplyAuthHeaders(request);

        using var response = await httpClient.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(ct);
            logger.LogWarning("Supabase delete failed ({Status}) for {Path}: {Body}", response.StatusCode, storagePath, body);
        }
    }

    private void ApplyAuthHeaders(HttpRequestMessage request)
    {
        var key = _options.SecretKey.Trim();
        request.Headers.Add("apikey", key);
        // Legacy JWT service_role keys require Authorization: Bearer; modern sb_secret_ keys are NOT JWTs.
        if (!key.StartsWith("sb_secret_", StringComparison.OrdinalIgnoreCase))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
        }
    }

    private static string EncodePath(string path) =>
        string.Join('/', path.Split('/', StringSplitOptions.RemoveEmptyEntries).Select(Uri.EscapeDataString));

    private static string SanitizeFileName(string fileName)
    {
        var baseName = Path.GetFileName(fileName);
        var cleaned = Regex.Replace(baseName, @"[^a-zA-Z0-9._-]", "_");
        return cleaned.Length > 100 ? cleaned[^100..] : cleaned;
    }
}
