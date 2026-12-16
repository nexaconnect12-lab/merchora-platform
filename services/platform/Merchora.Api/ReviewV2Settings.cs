using System.Text.RegularExpressions;
using Merchora.Application;
using Merchora.Application.ReviewV2;
using Merchora.Infrastructure;
using Npgsql;

namespace Merchora.Api;

public sealed record ReviewV2Settings(string FixtureId, string Issuer, string PublicIssuer, Guid ScopeId, string Reader)
{
    public static readonly ReviewV2Profile Profile = ReviewV2Profile.For(ReviewV2Purpose.BusinessReview);
    public override string ToString() => nameof(ReviewV2Settings);
    public static ReviewV2Settings? Read(IConfiguration config, IHostEnvironment environment)
    {
        if (!config.GetValue<bool>("ReviewV2:ReadEnabled")) return null;
        try
        {
            var id = config["ReviewV2:FixtureId"] ?? ""; var issuer = config["ReviewV2:Authority"] ?? ""; var publicIssuer = config["Identity:Authority"] ?? "";
            if (!environment.IsEnvironment("VerificationTesting") || !Regex.IsMatch(id, "^[a-f0-9]{32}$") ||
                !Uri.TryCreate(issuer, UriKind.Absolute, out var uri) || uri.Scheme != "https" || uri.Host != "localhost" || uri.Port <= 1024 ||
                uri.UserInfo.Length != 0 || uri.Query.Length != 0 || uri.Fragment.Length != 0 || issuer != uri.GetLeftPart(UriPartial.Authority) + "/realms/merchora-review-admin-" + id ||
                publicIssuer != uri.GetLeftPart(UriPartial.Authority) + "/realms/merchora-review-public-" + id || config["ReviewV2:Client"] != Profile.Client ||
                !ReviewV2Syntax.Id(config["ReviewV2:ScopeId"], out var scope) ||
                new[] { "ReviewV2:CompletionEnabled", "ReviewV2:DecisionEnabled", "ReviewV2:SecurityEnabled", "ReviewV2:AttestationsEnabled", "VerificationAdministration:Enabled", "VerificationCommands:Enabled" }
                    .Any(key => config.GetValue<bool>(key)) ||
                new[] { "Platform", "VerificationCommands", "VerificationReceipts" }.Any(key => !string.IsNullOrEmpty(config.GetConnectionString(key)))) throw new InvalidOperationException();
            var db = new NpgsqlConnectionStringBuilder(config.GetConnectionString("ReviewV2Reads") ?? "");
            if (db.Host != "127.0.0.1" || db.Port <= 1024 || db.Database != "admin_disposable" || db.Username != "review_reader_" + id || db.SearchPath != "review_it_" + id ||
                db.IncludeErrorDetail || db.LogParameters || !string.IsNullOrEmpty(db.Options) || db.Password is not { Length: 64 } password || !Regex.IsMatch(password, "^[a-fA-F0-9]{64}$")) throw new InvalidOperationException();
            var reader = new NpgsqlConnectionStringBuilder { Host = db.Host, Port = db.Port, Database = db.Database, Username = db.Username, Password = password,
                SearchPath = db.SearchPath, Pooling = false, Timeout = 2, CommandTimeout = 5 }.ConnectionString;
            _ = new OfflineReviewTrust(issuer, publicIssuer, Profile.Audience, Profile.Client);
            return new(id, issuer, publicIssuer, scope, reader);
        }
        catch { throw new InvalidOperationException("Only the isolated generated SELECT-only v2 read profile is supported."); }
    }
}
public sealed class ReviewV2ReadBoundary(ReviewV2Settings settings) : IHostedService
{
    public async Task StartAsync(CancellationToken ct)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct); deadline.CancelAfter(TimeSpan.FromSeconds(10));
        try
        {
            await using var db = new NpgsqlConnection(settings.Reader); await db.OpenAsync(deadline.Token);
            await ReviewPersistencePrivileges.ValidateAsync(db, "review_it_" + settings.FixtureId, ReviewStorageRole.Reader, deadline.Token);
            await using var scope = new NpgsqlCommand("SELECT EXISTS(SELECT 1 FROM \"ReviewScopes\" WHERE \"ScopeId\"=@scope)", db);
            scope.Parameters.AddWithValue("scope", settings.ScopeId);
            if (await scope.ExecuteScalarAsync(deadline.Token) is not true) throw new InvalidOperationException();
        }
        catch { throw new InvalidOperationException("V2 read database boundary validation failed."); }
    }
    public Task StopAsync(CancellationToken ct) => Task.CompletedTask;
}
