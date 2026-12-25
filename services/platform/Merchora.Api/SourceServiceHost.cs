using System.Net;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Threading.RateLimiting;
using Merchora.Application.Sources;
using Merchora.Infrastructure;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Server.Kestrel.Https;
using Npgsql;

namespace Merchora.Api;

public sealed record SourcePrepareCommand(Guid PermitId, Guid RequestId);
public sealed record SourceAcquireCommand(Guid RequestId);
public sealed record SourceWithdrawalPreviewCommand(Guid PermitId, SourceDependencyKey Root);
public sealed record SourceWithdrawCommand(Guid PermitId, SourceWithdrawalRequest Request, bool Confirmed);

public static class SourceServiceHost
{
    private const string Prefix = "/private/source-service/";
    private static readonly string[] Commands = ["prepare", "acquire", "admit", "withdrawal-preview", "withdraw"];
    public static async Task RunAsync(WebApplicationBuilder builder, SourceServiceSettings settings)
    {
        builder.Logging.ClearProviders(); // Owned generated private host: never emit token, URL/body or SQL diagnostics.
        using var certificate = settings.Certificate("server", settings.CertificatePassword);
        using var sourceClient = settings.Certificate("source-client", settings.SourceClientPassword);
        using var network = new GeneratedSourceNetwork(settings.Sources, sourceClient);
        var codec = new ReviewV2PrivateCodec(Convert.FromHexString(settings.Key), "session");
        builder.WebHost.ConfigureKestrel(server =>
        {
            server.Limits.MaxRequestBodySize = 16384;
            server.Listen(IPAddress.Loopback, settings.Port, listen => listen.UseHttps(certificate, https =>
            {
                https.SslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13;
                https.ClientCertificateMode = ClientCertificateMode.RequireCertificate;
                https.ClientCertificateValidation = (peer, _, _) => settings.Peer(peer);
            }));
        });
        builder.Services.AddSingleton<TimeProvider>(TimeProvider.System);
        var app = builder.Build();
        // Validate all actual non-owner profiles before listening. Never run migrations/provisioning here.
        foreach (var role in SourceServiceSettings.Roles)
        {
            await using var connection = new NpgsqlConnection(settings.Connections[role]); await connection.OpenAsync();
            await SourcePersistencePrivileges.ValidateAsync(connection, "review_it_" + settings.FixtureId, role);
        }
        using var limiter = new PartitionedSourceLimiter();
        app.Use(async (http, next) =>
        {
            http.Response.Headers.CacheControl = "no-store"; http.Response.Headers.Pragma = "no-cache";
            http.Response.Headers["Referrer-Policy"] = "no-referrer"; http.Response.Headers["X-Content-Type-Options"] = "nosniff";
            var raw = http.Features.Get<IHttpRequestFeature>()?.RawTarget ?? "";
            if (!http.Request.IsHttps || !settings.Peer(await http.Connection.GetClientCertificateAsync(http.RequestAborted))) { await Error(401).ExecuteAsync(http); return; }
            if (raw == "/health/live" && http.Request.Method == "GET") { await next(http); return; }
            if (!Commands.Any(c => raw == Prefix + c) || http.Request.Method != "POST") { await Error(404).ExecuteAsync(http); return; }
            if (http.Request.Headers.ContainsKey("Origin") || http.Request.Headers.ContainsKey("Cookie") || http.Request.Headers.ContainsKey("X-HTTP-Method-Override")) { await Error(400).ExecuteAsync(http); return; }
            var auth = http.Request.Headers.Authorization;
            if (auth.Count != 1 || auth[0] is not { } bearer || !bearer.StartsWith("Bearer ", StringComparison.Ordinal)) { await Error(401).ExecuteAsync(http); return; }
            var clock = http.RequestServices.GetRequiredService<TimeProvider>();
            var peer = (await http.Connection.GetClientCertificateAsync(http.RequestAborted))!;
            var credential = await SourceServiceAuthentication.Authenticate(bearer[7..], settings, peer.GetCertHashString(HashAlgorithmName.SHA256).ToLowerInvariant(), clock.GetUtcNow());
            if (credential is null) { await Error(401).ExecuteAsync(http); return; }
            using var lease = limiter.Limiter.AttemptAcquire(SourceStorageCodec.ActorHash(credential.Actor) + "/" + credential.Purpose);
            if (!lease.IsAcquired) { http.Response.Headers.RetryAfter = "60"; await Error(429).ExecuteAsync(http); return; }
            var original = http.RequestAborted; using var timeout = CancellationTokenSource.CreateLinkedTokenSource(original); timeout.CancelAfter(TimeSpan.FromSeconds(20));
            try
            {
                PostgresSourceStore Store(SourceStorageRole role) => new(settings.Connections[role], role, settings.Scopes, codec, clock, credential, true);
                var session = await Store(SourceStorageRole.Authentication).AuthenticateServiceAsync(timeout.Token);
                if (!session.Allowed) { await Failure(session.Error).ExecuteAsync(http); return; }
                if (http.Request.ContentType != "application/json" || http.Request.Headers.ContentEncoding.Count != 0) { await Error(415).ExecuteAsync(http); return; }
                if (http.Request.ContentLength > 16384) { await Error(413).ExecuteAsync(http); return; }
                using var body = new MemoryStream(); var bytes = new byte[2048];
                while (true) { var n = await http.Request.Body.ReadAsync(bytes, timeout.Token); if (n == 0) break; if (body.Length + n > 16384) { await Error(413).ExecuteAsync(http); return; } body.Write(bytes, 0, n); }
                var caller = session.Proposal!.Caller; var command = raw[Prefix.Length..];
                IResult result;
                if (command == "prepare")
                {
                    if (credential.Purpose != SourceServicePurpose.Operator) { await Error(403).ExecuteAsync(http); return; }
                    var c = SourceAcquisitionWire.Decode<SourcePrepareCommand>(body.ToArray());
                    if(c.PermitId==Guid.Empty||c.RequestId==Guid.Empty){await Error(400).ExecuteAsync(http);return;}
                    var r = await Store(SourceStorageRole.Acquisition).PrepareAcquisitionAsync(caller, c.PermitId, c.RequestId, timeout.Token);
                    result = r.Allowed ? Success(new { r.Proposal!.Id, r.Proposal.ValidUntil, r.Replayed }) : Failure(r.Error);
                }
                else if (command is "acquire" or "admit")
                {
                    if (credential.Purpose != SourceServicePurpose.Operator) { await Error(403).ExecuteAsync(http); return; }
                    var c = SourceAcquisitionWire.Decode<SourceAcquireCommand>(body.ToArray());
                    if(c.RequestId==Guid.Empty){await Error(400).ExecuteAsync(http);return;}
                    if (command == "acquire")
                    {
                        var r = await Store(SourceStorageRole.Acquisition).AcquireAsync(caller, c.RequestId, network, timeout.Token);
                        result = r.Allowed ? Success(new { r.Proposal!.Id, r.Proposal.ValidUntil, r.Replayed }) : Failure(r.Error);
                    }
                    else result = Receipt(await Store(SourceStorageRole.Admission).AdmitAcquiredAsync(caller, c.RequestId, timeout.Token));
                }
                else if (command == "withdrawal-preview")
                {
                    var c = SourceAcquisitionWire.Decode<SourceWithdrawalPreviewCommand>(body.ToArray());
                    var r = await Store(SourceStorageRole.Withdrawal).PreviewWithdrawalAsync(caller, c.PermitId, c.Root, ct: timeout.Token);
                    result = r.Allowed ? Success(r.Proposal!) : Failure(r.Error);
                }
                else
                {
                    var c = SourceAcquisitionWire.Decode<SourceWithdrawCommand>(body.ToArray());
                    result = !c.Confirmed ? Error(400) : Receipt(await Store(SourceStorageRole.Withdrawal).WithdrawAsync(caller, c.PermitId, c.Request, ct: timeout.Token));
                }
                await result.ExecuteAsync(http);
            }
            catch (System.Text.Json.JsonException) { await Error(400).ExecuteAsync(http); }
            catch (ArgumentException) { await Error(400).ExecuteAsync(http); }
            catch { if (http.Response.HasStarted || original.IsCancellationRequested) http.Abort(); else await Error(503).ExecuteAsync(http); }
        });
        app.MapGet("/health/live", () => Success(new { status = "live" }));
        await app.RunAsync();
    }
    private sealed class PartitionedSourceLimiter : IDisposable
    {
        internal readonly PartitionedRateLimiter<string> Limiter = PartitionedRateLimiter.Create<string, string>(key =>
            RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions { PermitLimit = 60, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
        public void Dispose() => Limiter.Dispose();
    }
    private static IResult Success<T>(T value) => Results.Bytes(SourceAcquisitionWire.Encode(value), "application/json");
    private static IResult Receipt(SourceStoreResult result) => result.Error is not null || result.Receipt is not { } r ? Failure(result.Error ?? SourceError.Unavailable) :
        Success(new { r.OperationId, r.EventId, r.RecordedAt, result.Replayed });
    private static IResult Failure(SourceError? error) => Error(error switch { SourceError.Denied or SourceError.Expired => 403, SourceError.Invalid => 400, SourceError.Conflict => 409, _ => 503 });
    private static IResult Error(int status) => Results.Json(new { error = status switch { 401 => "invalid_authentication", 403 => "access_denied", 404 => "resource_unavailable", 409 => "binding_conflict", 413 => "request_too_large", 415 => "unsupported_media", 429 => "rate_limited", 503 => "operation_unavailable", _ => "invalid_request" } }, statusCode: status);
}
