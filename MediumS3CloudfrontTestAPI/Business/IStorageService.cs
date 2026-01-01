namespace MediumS3CloudfrontTestAPI.Business;

public interface IStorageService
{
    // =========================================================
    // PUBLIC UPLOADS (CloudFront URL returns)
    // =========================================================

    Task<string> UploadPublicAsync(
        Stream fileStream,
        string fileName,
        string contentType,
        CancellationToken ct = default);

    Task<string> UploadPublicAsync(
        Stream fileStream,
        string fileName,
        string contentType,
        string scope,
        string objectId,
        CancellationToken ct = default);

    Task<string> UploadPublicAsync(
        IFormFile file,
        string scope,
        string objectId,
        CancellationToken ct = default);

    // =========================================================
    // PRIVATE UPLOADS (key returns)
    // =========================================================

    Task<string> UploadPrivateAsync(
        Stream fileStream,
        string fileName,
        string contentType,
        CancellationToken ct = default);

    Task<string> UploadPrivateAsync(
        IFormFile file,
        string fileName,
        CancellationToken ct = default);

    // =========================================================
    // PRESIGNED URLS
    // =========================================================

    string GeneratePreSignedGetUrl(string key, int minutesValid = 30);

    string GeneratePreSignedPutUrl(string key, string contentType, int minutesValid = 15);

    // =========================================================
    // DELETE
    // =========================================================

    Task DeleteAsync(string key, CancellationToken ct = default);

    Task DeleteManyAsync(IEnumerable<string> keys, CancellationToken ct = default);

    // =========================================================
    // READ
    // =========================================================

    Task<(Stream Stream, string ContentType)> OpenReadAsync(
        string key,
        CancellationToken ct = default);
}
