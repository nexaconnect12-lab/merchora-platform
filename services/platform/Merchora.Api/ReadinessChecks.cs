using System.Data.Common;
using System.Net;
using System.Text.Json;
using Merchora.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.IdentityModel.Tokens;

namespace Merchora.Api;

public sealed class DatabaseReadinessCheck(PlatformDbContext db) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            var expected = db.Database.GetMigrations().Order().ToArray();
            var applied = (await db.Database.GetAppliedMigrationsAsync(cancellationToken)).Order().ToArray();
            if (expected.Length == 0 || !expected.SequenceEqual(applied)) return Unavailable();
            // Validate all mapped columns without reading or returning business rows.
            await db.CheckCommercialSchema(cancellationToken);
            await db.StoreMemberships.AsNoTracking().Take(0).ToListAsync(cancellationToken);
            await db.UserProfiles.AsNoTracking().Take(0).ToListAsync(cancellationToken);
            await db.SellerProfiles.AsNoTracking().Take(0).ToListAsync(cancellationToken);
            await db.Tenants.AsNoTracking().Take(0).ToListAsync(cancellationToken);
            await db.TenantMembers.AsNoTracking().Take(0).ToListAsync(cancellationToken);
            await db.Stores.AsNoTracking().Take(0).ToListAsync(cancellationToken);
            await db.StoreMembers.AsNoTracking().Take(0).ToListAsync(cancellationToken);
            await db.StoreConfigurations.AsNoTracking().Take(0).ToListAsync(cancellationToken);
            await db.Set<StudioEvidence>().AsNoTracking().Take(0).ToListAsync(cancellationToken);
            await db.Set<StudioFact>().AsNoTracking().Take(0).ToListAsync(cancellationToken);
            await db.Set<StudioBlock>().AsNoTracking().Take(0).ToListAsync(cancellationToken);
            await db.Set<StudioAngle>().AsNoTracking().Take(0).ToListAsync(cancellationToken);
            await db.Set<StudioReceipt>().AsNoTracking().Take(0).ToListAsync(cancellationToken);
            await db.Set<StudioOriginal>().AsNoTracking().Take(0).ToListAsync(cancellationToken);
            await db.Set<StudioDraft>().AsNoTracking().Take(0).ToListAsync(cancellationToken);
            if (db.Database.IsNpgsql())
            {
                await db.Database.OpenConnectionAsync(cancellationToken);
                await using var command = db.Database.GetDbConnection().CreateCommand();
                command.CommandText = """
                    SELECT EXISTS (
                      SELECT 1 FROM pg_index i
                      WHERE i.indrelid = to_regclass(@table)
                        AND i.indisunique AND i.indisvalid AND i.indisready
                        AND i.indexprs IS NULL
                        AND ((NOT @ownerOnly AND i.indpred IS NULL)
                             OR (@ownerOnly AND pg_get_expr(i.indpred, i.indrelid) = '("Role" = 0)'))
                        AND (SELECT array_agg(a.attname::text ORDER BY k.ordinality)
                             FROM unnest(i.indkey) WITH ORDINALITY k(attnum, ordinality)
                             JOIN pg_attribute a ON a.attrelid = i.indrelid AND a.attnum = k.attnum
                             WHERE k.ordinality <= i.indnkeyatts)
                            = @columns)
                    """;
                foreach (var (table, columns, ownerOnly) in new[]
                {
                    ("\"StoreMemberships\"", new[] { "Issuer", "Subject", "TenantId", "StoreId" }, false),
                    ("\"UserProfiles\"", new[] { "Issuer", "Subject" }, false),
                    ("\"SellerProfiles\"", new[] { "UserProfileId" }, false),
                    ("\"Tenants\"", new[] { "SellerProfileId" }, false),
                    ("\"TenantMembers\"", new[] { "TenantId", "UserProfileId" }, false),
                    ("\"TenantMembers\"", new[] { "TenantId" }, true),
                    ("\"Stores\"", new[] { "Slug" }, false),
                    ("\"Stores\"", new[] { "TenantId", "Id" }, false),
                    ("\"StoreMembers\"", new[] { "TenantId", "StoreId", "UserProfileId" }, false),
                    ("\"StudioFacts\"", new[] { "TenantId", "StoreId", "GtinKey" }, false),
                    ("\"StudioFacts\"", new[] { "TenantId", "StoreId", "Field", "SkuKey" }, false),
                    ("\"StudioFacts\"", new[] { "TenantId", "StoreId", "DraftId", "Field" }, false),
                    ("\"StudioOriginals\"", new[] { "TenantId", "StoreId", "DraftId" }, false),
                    ("\"StudioOriginals\"", new[] { "ObjectId" }, false),
                    ("\"StudioDrafts\"", new[] { "TenantId", "StoreId", "Id" }, false),
                    ("\"StoreConfigurations\"", new[] { "TenantId", "StoreId" }, false)
                })
                {
                    command.Parameters.Clear();
                    var tableParameter = command.CreateParameter(); tableParameter.ParameterName = "table"; tableParameter.Value = table;
                    var columnParameter = command.CreateParameter(); columnParameter.ParameterName = "columns"; columnParameter.Value = columns;
                    var ownerParameter = command.CreateParameter(); ownerParameter.ParameterName = "ownerOnly"; ownerParameter.Value = ownerOnly;
                    command.Parameters.Add(tableParameter); command.Parameters.Add(columnParameter); command.Parameters.Add(ownerParameter);
                    if (await command.ExecuteScalarAsync(cancellationToken) is not true) return Unavailable();
                }
            }
            return HealthCheckResult.Healthy();
        }
        catch (Exception error) when (error is DbException or InvalidOperationException or TimeoutException or OperationCanceledException)
        {
            return Unavailable(); // Never attach database exceptions, credentials or private rows to health output/logs.
        }
    }
    private static HealthCheckResult Unavailable() => HealthCheckResult.Unhealthy("Database schema unavailable.");
}

public sealed class IdentityReadinessCheck(IHttpClientFactory clients, IConfiguration configuration, IHostEnvironment environment) : IHealthCheck
{
    public const string ClientName = "identity-readiness";
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            var authority = configuration["Identity:Authority"]?.TrimEnd('/');
            if (!Uri.TryCreate(authority, UriKind.Absolute, out var issuer) || issuer.Query.Length > 0 || issuer.Fragment.Length > 0 ||
                issuer.UserInfo.Length > 0 || (issuer.Scheme != "https" && !(environment.IsDevelopment() && issuer.IsLoopback && issuer.Scheme == "http")))
                return Unavailable();
            var metadataAddress = DevelopmentIdentityMetadata.Address(configuration, environment) ?? authority + "/.well-known/openid-configuration";
            var backchannel = new Uri(metadataAddress);
            using var http = clients.CreateClient(ClientName);
            using var discovery = await http.GetAsync(metadataAddress, cancellationToken);
            if (discovery.StatusCode != HttpStatusCode.OK) return Unavailable();
            using var metadata = JsonDocument.Parse(await discovery.Content.ReadAsStringAsync(cancellationToken));
            if (metadata.RootElement.GetProperty("issuer").GetString() != authority ||
                !Uri.TryCreate(metadata.RootElement.GetProperty("jwks_uri").GetString(), UriKind.Absolute, out var jwks) ||
                jwks.UserInfo.Length > 0 || jwks.Fragment.Length > 0 ||
                jwks.GetLeftPart(UriPartial.Authority) != backchannel.GetLeftPart(UriPartial.Authority) ||
                !jwks.AbsolutePath.StartsWith(issuer.AbsolutePath.TrimEnd('/') + "/", StringComparison.Ordinal))
                return Unavailable(); // No cross-origin redirects or metadata-directed requests to other services.
            using var keys = await http.GetAsync(jwks, cancellationToken);
            if (keys.StatusCode != HttpStatusCode.OK) return Unavailable();
            var keyJson = await keys.Content.ReadAsStringAsync(cancellationToken);
            using var keyDocument = JsonDocument.Parse(keyJson);
            if (!keyDocument.RootElement.TryGetProperty("keys", out var keyArray) || keyArray.ValueKind != JsonValueKind.Array || keyArray.GetArrayLength() == 0)
                return Unavailable();
            var signingKeys = new JsonWebKeySet(keyJson).GetSigningKeys();
            return signingKeys.Count > 0 ? HealthCheckResult.Healthy() : Unavailable();
        }
        catch (Exception error) when (error is HttpRequestException or OperationCanceledException or JsonException or
            InvalidOperationException or ArgumentException or KeyNotFoundException or SecurityTokenException)
        {
            return Unavailable();
        }
    }
    private static HealthCheckResult Unavailable() => HealthCheckResult.Unhealthy("Identity metadata unavailable.");
}
