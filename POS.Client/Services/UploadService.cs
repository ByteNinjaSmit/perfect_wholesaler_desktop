using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using POS.Client.DTOs;
using POS.Client.Models;
using POS.Client.Services.Interfaces;

namespace POS.Client.Services;

public class UploadService : IUploadService
{
    private readonly HttpClient _http;

    // Keep in step with the server (upload.middleware.ts): JPEG / PNG / WebP, 4 MB.
    private const long MaxBytes = 4 * 1024 * 1024;

    public UploadService(IHttpClientFactory factory)
    {
        _http = factory.CreateClient("POS");
    }

    public async Task<ApiResponse<UploadedAsset>> UploadImageAsync(string filePath, string folder)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            return Fail("File not found.");

        var info = new FileInfo(filePath);
        if (info.Length == 0) return Fail("File is empty.");
        if (info.Length > MaxBytes) return Fail("Image too large (max 4 MB).");

        var contentType = Path.GetExtension(filePath).ToLowerInvariant() switch
        {
            ".png"          => "image/png",
            ".webp"         => "image/webp",
            ".jpg" or ".jpeg" => "image/jpeg",
            _               => null,
        };
        if (contentType == null) return Fail("Unsupported image type. Use JPEG, PNG or WebP.");

        using var form = new MultipartFormDataContent();
        var bytes = await File.ReadAllBytesAsync(filePath);
        var fileContent = new ByteArrayContent(bytes);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        form.Add(fileContent, "file", Path.GetFileName(filePath));
        form.Add(new StringContent(folder), "folder");

        var resp = await _http.PostAsync("uploads/image", form);
        return await resp.Content.ReadFromJsonAsync<ApiResponse<UploadedAsset>>()
               ?? Fail("No response from server.");
    }

    private static ApiResponse<UploadedAsset> Fail(string message) =>
        new() { Success = false, Message = message };
}
