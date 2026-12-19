using System.Net;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Merchora.Application;
using Merchora.Domain;
using Merchora.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Npgsql;
using Xunit;

namespace Merchora.Tests.Live;

[Trait("Category", "Live")]
public sealed class LiveSecurityTests(LiveStack stack) : IClassFixture<LiveStack>
{
    // Share the existing stack; a skipped native case must not own another class fixture.
    [MobileFact]
    public Task SellerMobileUsesAndroidSystemBrowserAndSecureStorage() => LiveSellerMobileTests.AndroidSystemBrowserAndSecureStorageUsePrivateDiscovery(stack);

    [MobileFact]
    public Task SellerMobileCompletesNativeSetupAndRevisionConflict() => LiveSellerMobileTests.AndroidCompleteSetupUsesRealOwnedCommands(stack);

    [LiveFact]
    public Task SellerOnboardingCreatesOneOwnedTenantAndPreservesIsolation() => LiveSellerOnboardingTests.OnboardingIsAtomicScopedAndDoesNotRegrantRevokedOwnership(stack);

    [LiveFact]
    public Task StoresAreConcurrentPrivateAndProfileScoped() => LiveStoreTests.CreationAndIsolation(stack);

    [LiveFact]
    public Task StoreConfigurationIsPrivateAndRejectsConcurrentStaleWrites() => LiveStoreConfigurationTests.ConfigurationConcurrencyAndIsolation(stack);

    [LiveFact]
    public Task OwnerStoreDiscoveryIsPaginatedPrivateAndReflectsRevocation() => LiveStoreDiscoveryTests.DiscoveryIsScopedAndPaginated(stack);

    [LiveFact]
    public Task SellerWebUsesRealBrowserLoginAndPrivateServerSessions() => LiveSellerWebTests.BrowserSecurityAndDashboard(stack);

    [LiveFact]
    public Task SharedProfileProvisioningUsesOneAccountAcrossClientsAndConcurrentRequests() => LiveUserProfileTests.SharedAccountIsConcurrentSelfOnlyAndDoesNotGrantAccess(stack);

    [LiveFact]
    public Task ProfileIdentityReferencesAreExactAndUniquelyEnforced() => LiveUserProfileTests.DatabaseIdentityReferencesAreExactAndUnique(stack);

    [LiveFact]
    public Task RealmScopeUpgradePreservesConfigurationAndIsIdempotent() => LiveOperationsTests.UpgradeIsAdditiveIdempotentAndPreflightsConflicts(stack);

    [LiveFact]
    public Task ReadinessDetectsSchemaAndDatabaseOutageThenRecovers() => LiveOperationsTests.DatabaseSchemaAndOutageRecovery(stack);

    [LiveFact]
    public Task ReadinessDetectsIdentityOutageThenRecovers() => LiveOperationsTests.IdentityOutageRecovery(stack);

    [LiveFact]
    public async Task DiscoveryUsesShippedAudienceMapperAndOnlyReviewedLocalSellerWebMayBeEnabled()
    {
        var discovery = JsonNode.Parse(await stack.Http.GetStringAsync(stack.Issuer + "/.well-known/openid-configuration"))!;
        Assert.Equal(stack.Issuer, discovery["issuer"]!.GetValue<string>());
        Assert.Contains("S256", discovery["code_challenge_methods_supported"]!.AsArray().Select(value => value!.GetValue<string>()));
        var keys = JsonNode.Parse(await stack.Http.GetStringAsync(discovery["jwks_uri"]!.GetValue<string>()))!["keys"]!.AsArray();
        var jwt = new JsonWebToken(await stack.Token());
        Assert.Equal(stack.Issuer, jwt.Issuer);
        Assert.Equal(stack.MemberSubject, jwt.Subject);
        Assert.Contains("merchora-api", jwt.Audiences);
        Assert.Contains(keys, key => key!["kid"]!.GetValue<string>() == jwt.Kid);

        var clients = (await stack.AdminGet("merchora/clients")).AsArray();
        foreach (var app in new[] { "customer", "seller", "studio" })
            foreach (var surface in new[] { "mobile", "web" })
            {
                var client = clients.Single(client => client!["clientId"]!.GetValue<string>() == $"merchora-{app}-{surface}")!;
                if (app == "seller" && surface == "web" && client["enabled"]!.GetValue<bool>())
                {
                    Assert.False(client["publicClient"]!.GetValue<bool>());
                    Assert.False(client["directAccessGrantsEnabled"]!.GetValue<bool>());
                    Assert.False(client["implicitFlowEnabled"]!.GetValue<bool>());
                    Assert.False(client["serviceAccountsEnabled"]!.GetValue<bool>());
                    Assert.Equal("S256", client["attributes"]!["pkce.code.challenge.method"]!.GetValue<string>());
                    Assert.Equal("http://127.0.0.1:3000/auth/callback", Assert.Single(client["redirectUris"]!.AsArray())!.GetValue<string>());
                    Assert.Equal("http://127.0.0.1:3000/?signedout=1", client["attributes"]!["post.logout.redirect.uris"]!.GetValue<string>());
                    Assert.Empty(client["webOrigins"]!.AsArray());
                }
                else if (app == "seller" && surface == "mobile" && client["enabled"]!.GetValue<bool>())
                {
                    Assert.Equal("1", Environment.GetEnvironmentVariable("MERCHORA_LIVE_MOBILE_ACTIVATED"));
                    Assert.True(client["publicClient"]!.GetValue<bool>());
                    Assert.True(client["standardFlowEnabled"]!.GetValue<bool>());
                    Assert.False(client["directAccessGrantsEnabled"]!.GetValue<bool>());
                    Assert.False(client["implicitFlowEnabled"]!.GetValue<bool>());
                    Assert.False(client["serviceAccountsEnabled"]!.GetValue<bool>());
                    Assert.False(client["fullScopeAllowed"]!.GetValue<bool>());
                    Assert.Equal("S256", client["attributes"]!["pkce.code.challenge.method"]!.GetValue<string>());
                    Assert.Equal("dev.merchora.seller:/oauthredirect", Assert.Single(client["redirectUris"]!.AsArray())!.GetValue<string>());
                    Assert.Equal("dev.merchora.seller:/logout", client["attributes"]!["post.logout.redirect.uris"]!.GetValue<string>());
                    Assert.Empty(client["webOrigins"]!.AsArray());
                    Assert.Empty(client["optionalClientScopes"]!.AsArray());
                }
                else Assert.False(client["enabled"]!.GetValue<bool>());
            }
        Assert.False((await stack.AdminGet("merchora-admin"))["enabled"]!.GetValue<bool>());
    }

    [LiveFact]
    public async Task PkceRequiresChallengeMatchingVerifierAndSingleUseCode()
    {
        using var missing = await stack.Http.GetAsync(stack.AuthorizationUrl(stack.Realm, "pkce", "test-state", null));
        Assert.Equal(HttpStatusCode.Found, missing.StatusCode);
        var missingQuery = QueryHelpers.ParseQuery(missing.Headers.Location!.Query);
        Assert.Equal("invalid_request", missingQuery["error"].ToString());
        Assert.False(missingQuery.ContainsKey("code"));
        var plainUrl = stack.AuthorizationUrl(stack.Realm, "pkce", "test-state", "invalid-plain-challenge")
            .Replace("code_challenge_method=S256", "code_challenge_method=plain", StringComparison.Ordinal);
        using var plain = await stack.Http.GetAsync(plainUrl);
        Assert.Equal(HttpStatusCode.Found, plain.StatusCode);
        Assert.Equal("invalid_request", QueryHelpers.ParseQuery(plain.Headers.Location!.Query)["error"].ToString());
        var wrong = await stack.Authorize();
        using var wrongExchange = await stack.Exchange(wrong.Code, Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(48)));
        Assert.Equal(HttpStatusCode.BadRequest, wrongExchange.StatusCode);
        var valid = await stack.Authorize();
        using var first = await stack.Exchange(valid.Code, valid.Verifier);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        using var replay = await stack.Exchange(valid.Code, valid.Verifier);
        Assert.Equal(HttpStatusCode.BadRequest, replay.StatusCode);
    }

    [LiveFact]
    public async Task PostgreSqlMembershipEnforcesScopePermissionRevocationAndUniqueConstraint()
    {
        var member = await stack.Token();
        var stranger = await stack.Token(username: "stranger");
        await using var db = stack.NewDb();
        var membership = await StoreTestData.Seed(db, new(stack.Issuer, stack.MemberSubject), edit: false);
        var tenant = membership.TenantId; var store = membership.StoreId;
        await stack.CheckBoth(tenant, store, member, HttpStatusCode.Forbidden); // Approval permission alone is not edit permission.
        membership.CanEditProducts = true; await db.SaveChangesAsync();
        await stack.CheckBoth(tenant, store, member, HttpStatusCode.OK);
        await stack.CheckBoth(Guid.NewGuid(), store, member, HttpStatusCode.Forbidden);
        await stack.CheckBoth(tenant, Guid.NewGuid(), member, HttpStatusCode.Forbidden);
        await stack.CheckBoth(tenant, store, stranger, HttpStatusCode.Forbidden);

        var authorization = new StoreAuthorization(db);
        Assert.False(await authorization.AllowsAsync(new(stack.Issuer + "-other", stack.MemberSubject), tenant, store, StorePermission.EditProducts, default));
        db.ChangeTracker.Clear();
        db.Add(new StoreMember { TenantId = tenant, StoreId = store, UserProfileId = membership.UserProfileId });
        var duplicate = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal(PostgresErrorCodes.UniqueViolation, Assert.IsType<PostgresException>(duplicate.InnerException).SqlState);
        db.ChangeTracker.Clear();
        membership = await db.StoreMembers.SingleAsync(item => item.StoreId == store);
        membership.CanEditProducts = false; await db.SaveChangesAsync();
        await stack.CheckBoth(tenant, store, member, HttpStatusCode.Forbidden);
        db.Remove(membership); await db.SaveChangesAsync();
        await stack.CheckBoth(tenant, store, member, HttpStatusCode.Forbidden);
    }

    [LiveFact]
    public async Task RealBearerValidationRejectsMissingTamperedWrongAudienceAndWrongIssuerTokens()
    {
        await using var db = stack.NewDb();
        var membership = await StoreTestData.Seed(db, new(stack.Issuer, stack.MemberSubject));
        var tenant = membership.TenantId; var store = membership.StoreId;
        var valid = await stack.Token();
        await stack.CheckBoth(tenant, store, valid, HttpStatusCode.OK);
        await stack.CheckBoth(tenant, store, null, HttpStatusCode.Unauthorized);
        var pieces = valid.Split('.');
        var signature = Base64UrlEncoder.DecodeBytes(pieces[2]); signature[0] ^= 1;
        var tampered = $"{pieces[0]}.{pieces[1]}.{Base64UrlEncoder.Encode(signature)}";
        await stack.CheckBoth(tenant, store, tampered, HttpStatusCode.Unauthorized);
        await stack.CheckBoth(tenant, store, await stack.Token("no-audience"), HttpStatusCode.Unauthorized);
        await stack.CheckBoth(tenant, store, await stack.Token(realm: stack.OtherRealm), HttpStatusCode.Unauthorized);
    }

    [LiveFact]
    public async Task RealShortLivedTokenExpiresAfterExplicitThirtySecondClockTolerance()
    {
        await using var db = stack.NewDb();
        var membership = await StoreTestData.Seed(db, new(stack.Issuer, stack.MemberSubject));
        var tenant = membership.TenantId; var store = membership.StoreId;
        var token = await stack.Token("short-lived");
        var jwt = new JsonWebToken(token);
        Assert.InRange(jwt.ValidTo - jwt.IssuedAt, TimeSpan.Zero, TimeSpan.FromSeconds(2));
        await stack.CheckBoth(tenant, store, token, HttpStatusCode.OK);
        var delay = jwt.ValidTo.AddSeconds(31) - DateTime.UtcNow;
        Assert.True(delay < TimeSpan.FromSeconds(40), "Expiry test token must remain short-lived.");
        if (delay > TimeSpan.Zero) await Task.Delay(delay);
        await stack.CheckBoth(tenant, store, token, HttpStatusCode.Unauthorized);
    }

}
