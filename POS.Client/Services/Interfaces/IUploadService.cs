using POS.Client.DTOs;
using POS.Client.Models;

namespace POS.Client.Services.Interfaces;

/// <summary>Image uploads to server object storage (S3 / MinIO).</summary>
public interface IUploadService
{
    /// <param name="folder">Server allow-list: "signatures" or "logos".</param>
    Task<ApiResponse<UploadedAsset>> UploadImageAsync(string filePath, string folder);
}
