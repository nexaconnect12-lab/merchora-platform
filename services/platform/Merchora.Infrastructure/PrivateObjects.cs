using System.Net;
using Amazon.S3;
using Amazon.S3.Model;
using Merchora.Application;

namespace Merchora.Infrastructure;

public sealed class PrivateObjects : IPrivateObjects, IDisposable
{
    private readonly AmazonS3Client? client;
    private readonly string? bucket;
    public bool Enabled => client != null;

    private readonly string prefix;
    public PrivateObjects(string? endpoint, string? bucket, string? access, string? secret, bool development, bool documents=false)
    {
        prefix = documents ? "studio/evidence/" : "studio/originals/";
        if (new[] { endpoint, bucket, access, secret }.All(string.IsNullOrEmpty)) return;
        if (!Uri.TryCreate(endpoint, UriKind.Absolute, out var uri) ||
            !(uri.Scheme == "https" || development && uri.Scheme == "http" && uri.Host == "127.0.0.1") ||
            uri.UserInfo != "" || uri.PathAndQuery != "/" || uri.Fragment != "" ||
            string.IsNullOrWhiteSpace(bucket) || !System.Text.RegularExpressions.Regex.IsMatch(bucket, @"\A[a-z0-9][a-z0-9-]{1,61}[a-z0-9]\z") ||
            string.IsNullOrWhiteSpace(access) || string.IsNullOrWhiteSpace(secret))
            throw new InvalidOperationException("Invalid private Studio storage configuration.");
        this.bucket = bucket;
        client = new AmazonS3Client(access, secret, new AmazonS3Config
        {
            ServiceURL = endpoint, ForcePathStyle = true, AuthenticationRegion = "us-east-1",
            MaxErrorRetry = 0, Timeout = TimeSpan.FromSeconds(10)
        });
    }

    private string Key(Guid id) => $"{prefix}{id:N}";

    public async Task<bool> CreateOnly(Guid key, byte[] bytes, CancellationToken ct)
    {
        using var stream = new MemoryStream(bytes, writable: false);
        try
        {
            await client!.PutObjectAsync(new PutObjectRequest
            {
                BucketName = bucket, Key = Key(key), InputStream = stream, IfNoneMatch = "*",
                ContentType = "application/octet-stream", UseChunkEncoding = false
            }, ct);
            return true;
        }
        catch (AmazonS3Exception e) when (e.StatusCode == HttpStatusCode.PreconditionFailed) { return false; }
    }

    public async Task<byte[]?> Get(Guid key, int expectedLength, CancellationToken ct)
    {
        using var response = await client!.GetObjectAsync(bucket, Key(key), ct);
        if (response.ContentLength != expectedLength || expectedLength is < 1 or > OriginalLimits.Bytes) return null;
        var bytes = new byte[expectedLength];
        await response.ResponseStream.ReadExactlyAsync(bytes, ct);
        return bytes;
    }

    public void Dispose() => client?.Dispose();
}
