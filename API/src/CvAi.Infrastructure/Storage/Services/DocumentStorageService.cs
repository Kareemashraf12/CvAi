using Amazon.S3;
using Amazon.S3.Model;
using CvAi.Application.Abstractions.Files;
using CvAi.Infrastructure.Storage.Settings;

namespace CvAi.Infrastructure.Storage.Services;

public sealed class DocumentStorageService : IDocumentStorageService
{
    private const int SignedUrlExpirationMinutes = 10;

    private readonly IAmazonS3 _s3Client;
    private readonly S3StorageSettings _settings;

    public DocumentStorageService(
        IAmazonS3 s3Client,
        S3StorageSettings settings)
    {
        _s3Client = s3Client;
        _settings = settings;
    }

    public async Task<string> UploadAsync(
        string key,
        Stream content,
        string contentType,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentNullException.ThrowIfNull(content);

        await EnsureBucketExistsAsync(cancellationToken);

        var request = new PutObjectRequest
        {
            BucketName = _settings.BucketName,
            Key = key,
            InputStream = content,
            ContentType = string.IsNullOrWhiteSpace(contentType)
                ? "application/octet-stream"
                : contentType
        };

        await _s3Client.PutObjectAsync(request, cancellationToken);

        return key;
    }

    public async Task<string?> GetDownloadUrlAsync(
        string? key,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(key))
            return null;

        if (_settings.UsePublicUrls &&
            !string.IsNullOrWhiteSpace(_settings.PublicBaseUrl))
        {
            return $"{_settings.PublicBaseUrl.TrimEnd('/')}/{key}";
        }

        var request = new GetPreSignedUrlRequest
        {
            BucketName = _settings.BucketName,
            Key = key,
            Verb = HttpVerb.GET,
            Expires = DateTime.UtcNow.AddMinutes(SignedUrlExpirationMinutes)
        };

        return await _s3Client.GetPreSignedURLAsync(request);
    }

    private async Task EnsureBucketExistsAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _s3Client.PutBucketAsync(
                _settings.BucketName,
                cancellationToken);
        }
        catch (AmazonS3Exception ex) when (
            ex.ErrorCode is "BucketAlreadyExists" or "BucketAlreadyOwnedByYou")
        {
            // Bucket already present — the common case after first run.
        }
    }

    public async Task<Stream> DownloadAsync(
        string key,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        var response = await _s3Client.GetObjectAsync(
            _settings.BucketName,
            key,
            cancellationToken);

        var stream = new MemoryStream();
        await response.ResponseStream.CopyToAsync(stream, cancellationToken);
        stream.Position = 0;

        return stream;
    }

    public async Task DeleteAsync(
        string? key,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(key))
            return;

        await _s3Client.DeleteObjectAsync(
            _settings.BucketName,
            key,
            cancellationToken);
    }
}
