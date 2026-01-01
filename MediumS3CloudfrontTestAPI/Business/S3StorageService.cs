using Amazon;
using Amazon.S3;
using Amazon.S3.Model;

namespace MediumS3CloudfrontTestAPI.Business;

public sealed class S3StorageService : IStorageService
{
    private readonly IAmazonS3 _s3;
    private readonly string _bucketName;
    private readonly string _cloudFrontDomain;
    private readonly ILogger<S3StorageService> _logger;

    private const string PublicFolder = "public/";
    private const string PrivateFolder = "private/";

    public S3StorageService(IConfiguration config, ILogger<S3StorageService> logger)
    {
        var accessKey = config["AWS:AccessKey"];
        var secretKey = config["AWS:SecretKey"];
        var regionName = config["AWS:Region"];

        _bucketName = config["AWS:BucketName"] ?? throw new ArgumentNullException("AWS:BucketName");
        _cloudFrontDomain = config["AWS:CloudFrontDomain"] ?? throw new ArgumentNullException("AWS:CloudFrontDomain");

        if (string.IsNullOrWhiteSpace(accessKey)) throw new ArgumentNullException("AWS:AccessKey");
        if (string.IsNullOrWhiteSpace(secretKey)) throw new ArgumentNullException("AWS:SecretKey");
        if (string.IsNullOrWhiteSpace(regionName)) throw new ArgumentNullException("AWS:Region");

        var region = RegionEndpoint.GetBySystemName(regionName);

        _s3 = new AmazonS3Client(accessKey, secretKey, region);
        _logger = logger;
    }

    // =========================================================
    // PUBLIC UPLOADS (CloudFront URL returns)
    // =========================================================

    public async Task<string> UploadPublicAsync(Stream fileStream, string fileName, string contentType, CancellationToken ct = default)
    {
        if (fileStream is null) throw new ArgumentNullException(nameof(fileStream));
        if (string.IsNullOrWhiteSpace(fileName)) throw new ArgumentNullException(nameof(fileName));
        if (string.IsNullOrWhiteSpace(contentType)) contentType = "application/octet-stream";

        var safeName = SanitizeFileName(fileName);
        var key = $"{PublicFolder}{safeName}";

        await PutObjectAsync(key, fileStream, contentType, ct);

        // Return CloudFront URL
        return $"https://{_cloudFrontDomain}/{key}";
    }

    public async Task<string> UploadPublicAsync(
        Stream fileStream,
        string fileName,
        string contentType,
        string scope,
        string objectId,
        CancellationToken ct = default)
    {
        if (fileStream is null) throw new ArgumentNullException(nameof(fileStream));
        if (string.IsNullOrWhiteSpace(fileName)) throw new ArgumentNullException(nameof(fileName));
        if (string.IsNullOrWhiteSpace(scope)) throw new ArgumentNullException(nameof(scope));
        if (string.IsNullOrWhiteSpace(objectId)) throw new ArgumentNullException(nameof(objectId));
        if (string.IsNullOrWhiteSpace(contentType)) contentType = "application/octet-stream";

        var safeName = SanitizeFileName(fileName);
        var safeScope = SanitizePathPart(scope);
        var safeObjectId = SanitizePathPart(objectId);

        var key = $"{PublicFolder}{safeScope}/{safeObjectId}/{safeName}";

        await PutObjectAsync(key, fileStream, contentType, ct);

        return $"https://{_cloudFrontDomain}/{key}";
    }

    public async Task<string> UploadPublicAsync(IFormFile file, string scope, string objectId, CancellationToken ct = default)
    {
        if (file is null) throw new ArgumentNullException(nameof(file));
        var fileName = file.FileName;
        var contentType = string.IsNullOrWhiteSpace(file.ContentType) ? "application/octet-stream" : file.ContentType;

        await using var stream = file.OpenReadStream();
        return await UploadPublicAsync(stream, fileName, contentType, scope, objectId, ct);
    }

    // =========================================================
    // PRIVATE UPLOADS (key returns)
    // =========================================================

    public async Task<string> UploadPrivateAsync(Stream fileStream, string fileName, string contentType, CancellationToken ct = default)
    {
        if (fileStream is null) throw new ArgumentNullException(nameof(fileStream));
        if (string.IsNullOrWhiteSpace(fileName)) throw new ArgumentNullException(nameof(fileName));
        if (string.IsNullOrWhiteSpace(contentType)) contentType = "application/octet-stream";

        var safeName = SanitizeFileName(fileName);
        var key = $"{PrivateFolder}{safeName}";

        await PutObjectAsync(key, fileStream, contentType, ct);
        return key; // Keep private: return key, not a public URL
    }

    public async Task<string> UploadPrivateAsync(IFormFile file, string fileName, CancellationToken ct = default)
    {
        if (file is null) throw new ArgumentNullException(nameof(file));
        if (string.IsNullOrWhiteSpace(fileName)) fileName = file.FileName;

        await using var stream = file.OpenReadStream();
        var contentType = string.IsNullOrWhiteSpace(file.ContentType) ? "application/octet-stream" : file.ContentType;

        return await UploadPrivateAsync(stream, fileName, contentType, ct);
    }

    // =========================================================
    // PRESIGNED URLS
    // =========================================================

    public string GeneratePreSignedGetUrl(string key, int minutesValid = 30)
    {
        if (string.IsNullOrWhiteSpace(key)) throw new ArgumentNullException(nameof(key));

        var request = new GetPreSignedUrlRequest
        {
            BucketName = _bucketName,
            Key = key,
            Expires = DateTime.UtcNow.AddMinutes(minutesValid),
            Verb = HttpVerb.GET
        };

        return _s3.GetPreSignedURL(request);
    }

    public string GeneratePreSignedPutUrl(string key, string contentType, int minutesValid = 15)
    {
        if (string.IsNullOrWhiteSpace(key)) throw new ArgumentNullException(nameof(key));
        if (string.IsNullOrWhiteSpace(contentType)) contentType = "application/octet-stream";

        var request = new GetPreSignedUrlRequest
        {
            BucketName = _bucketName,
            Key = key,
            Expires = DateTime.UtcNow.AddMinutes(minutesValid),
            Verb = HttpVerb.PUT,
            ContentType = contentType
        };

        return _s3.GetPreSignedURL(request);
    }

    // =========================================================
    // DELETE
    // =========================================================

    public Task DeleteAsync(string key, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(key)) throw new ArgumentNullException(nameof(key));

        return _s3.DeleteObjectAsync(new DeleteObjectRequest
        {
            BucketName = _bucketName,
            Key = key
        }, ct);
    }

    public async Task DeleteManyAsync(IEnumerable<string> keys, CancellationToken ct = default)
    {
        if (keys is null) throw new ArgumentNullException(nameof(keys));

        var list = keys.Where(k => !string.IsNullOrWhiteSpace(k))
                       .Distinct()
                       .Select(k => new KeyVersion { Key = k })
                       .ToList();

        if (list.Count == 0) return;

        await _s3.DeleteObjectsAsync(new DeleteObjectsRequest
        {
            BucketName = _bucketName,
            Objects = list
        }, ct);
    }

    // =========================================================
    // READ
    // =========================================================

    public async Task<(Stream Stream, string ContentType)> OpenReadAsync(string key, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(key)) throw new ArgumentNullException(nameof(key));

        try
        {
            // Not using "using var resp" because ResponseStream depends on response lifetime.
            // We'll copy to MemoryStream and dispose response safely.
            var resp = await _s3.GetObjectAsync(new GetObjectRequest
            {
                BucketName = _bucketName,
                Key = key
            }, ct);

            using (resp)
            {
                var ms = new MemoryStream();
                await resp.ResponseStream.CopyToAsync(ms, ct);
                ms.Position = 0;

                var contentType = resp.Headers.ContentType ?? "application/octet-stream";
                return (ms, contentType);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "S3 read failed. Bucket={Bucket} Key={Key}", _bucketName, key);
            throw;
        }
    }

    // =========================================================
    // INTERNAL
    // =========================================================

    private async Task PutObjectAsync(string key, Stream stream, string contentType, CancellationToken ct)
    {
        try
        {
            if (stream.CanSeek) stream.Position = 0;

            var req = new PutObjectRequest
            {
                BucketName = _bucketName,
                Key = key,
                InputStream = stream,
                ContentType = contentType,

                // Recommended when using CloudFront OAC/OAI:
                // Keep objects private; access comes through CloudFront.
                CannedACL = S3CannedACL.Private
            };

            await _s3.PutObjectAsync(req, ct);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "S3 upload failed. Bucket={Bucket} Key={Key}", _bucketName, key);
            throw;
        }
    }

    private static string SanitizeFileName(string fileName)
    {
        // Very small demo sanitization: keep last segment, remove path chars
        fileName = fileName.Replace("\\", "/");
        fileName = fileName.Split('/').LastOrDefault() ?? "file";

        foreach (var c in Path.GetInvalidFileNameChars())
            fileName = fileName.Replace(c, '_');

        return fileName;
    }

    private static string SanitizePathPart(string part)
    {
        part = part.Replace("\\", "/");
        part = part.Trim('/');

        // Prevent "../" etc.
        part = part.Replace("..", "_");

        foreach (var c in Path.GetInvalidFileNameChars())
            part = part.Replace(c, '_');

        return part;
    }
}
