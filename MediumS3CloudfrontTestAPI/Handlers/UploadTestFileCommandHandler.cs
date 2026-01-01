using MediatR;
using MediumS3CloudfrontTestAPI.Business;
using System.Security.Cryptography;

namespace MediumS3CloudfrontTestAPI.Handlers;

public record UploadTestFileCommand(
    IFormFile File,
    Guid ObjectId,
    int Order = 0
) : IRequest<UploadTestFileResponse>;

public record UploadTestFileResponse(
    string Kind,
    string Url,
    string Key,
    string FileName,
    string ContentType,
    string Sha256
);

public sealed class UploadTestFileCommandHandler(
    [FromKeyedServices("S3")] IStorageService storage,
    ILogger<UploadTestFileCommandHandler> logger
) : IRequestHandler<UploadTestFileCommand, UploadTestFileResponse>
{
    public async Task<UploadTestFileResponse> Handle(UploadTestFileCommand request, CancellationToken ct)
    {
        if (request.File is null || request.File.Length <= 0)
            throw new ArgumentException("File is required.", nameof(request.File));

        if (request.ObjectId == Guid.Empty)
            throw new ArgumentException("ObjectId is required.", nameof(request.ObjectId));

        var file = request.File;

        var contentType = string.IsNullOrWhiteSpace(file.ContentType)
            ? "application/octet-stream"
            : file.ContentType;

        var originalName = string.IsNullOrWhiteSpace(file.FileName) ? "file" : file.FileName.Trim();
        var fileName = SanitizeFileName(originalName);

        var sha256 = await ComputeSha256HexAsync(file, ct);

        var kind = MediaKindClassifier.Classify(contentType, fileName).ToString();

        var keyFileName = $"{sha256}_{fileName}";
        var scope = "test";
        var objectId = request.ObjectId.ToString("N");

        await using var stream = file.OpenReadStream();
        var url = await storage.UploadPublicAsync(
            stream,
            keyFileName,
            contentType,
            scope,
            objectId,
            ct);

        var key = $"public/{scope}/{objectId}/{keyFileName}";

        logger.LogInformation("Uploaded file. Key={Key} Url={Url} ContentType={ContentType}", key, url, contentType);

        return new UploadTestFileResponse(
            Kind: kind,
            Url: url,
            Key: key,
            FileName: originalName,
            ContentType: contentType,
            Sha256: sha256
        );
    }

    private static async Task<string> ComputeSha256HexAsync(IFormFile file, CancellationToken ct)
    {
        await using var s = file.OpenReadStream();
        using var sha = SHA256.Create();
        var hash = await sha.ComputeHashAsync(s, ct);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static string SanitizeFileName(string fileName)
    {
        fileName = fileName.Replace("\\", "/");
        fileName = fileName.Split('/').LastOrDefault() ?? "file";

        foreach (var c in Path.GetInvalidFileNameChars())
            fileName = fileName.Replace(c, '_');

        return fileName;
    }
}

// -------------------- Helpers (tiny, Medium-friendly) --------------------

public enum MediaKind { Image, Video, Document }

public static class MediaKindClassifier
{
    public static MediaKind Classify(string? contentType, string fileName)
    {
        var ct = (contentType ?? "").ToLowerInvariant();
        var ext = (Path.GetExtension(fileName) ?? "").ToLowerInvariant();

        if (ct.StartsWith("image/") || ext is ".jpg" or ".jpeg" or ".png" or ".webp" or ".gif" or ".bmp")
            return MediaKind.Image;

        if (ct.StartsWith("video/") || ext is ".mp4" or ".mov" or ".mkv" or ".webm")
            return MediaKind.Video;

        return MediaKind.Document;
    }
}
