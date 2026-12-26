using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Merchora.Application;
using Merchora.Domain;
using Merchora.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;
using Xunit;

namespace Merchora.Tests.Live;

internal static class LiveSellerWebTests
{
    public static async Task BrowserSecurityAndDashboard(LiveStack stack)
    {
        var root = Environment.GetEnvironmentVariable("MERCHORA_LIVE_REPO_ROOT")!;
        var web = Path.Combine(root, "apps", "seller-web");
        Assert.True(File.Exists(Path.Combine(web, ".next", "BUILD_ID")), "Build seller-web before running live tests.");
        using var listener = new TcpListener(IPAddress.Loopback, 0); listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port; listener.Stop();
        var origin = $"http://127.0.0.1:{port}";
        var secret = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var clients = (await stack.AdminGet(stack.Realm + "/clients")).AsArray();
        var template = clients.Single(c => c!["clientId"]!.GetValue<string>() == "merchora-seller-web")!.DeepClone();
        template.AsObject().Remove("id"); template["clientId"] = "seller-web-integration";
        template["enabled"] = true; template["secret"] = secret; template["publicClient"] = false;
        template["clientAuthenticatorType"] = "client-secret";
        template["redirectUris"] = new JsonArray(origin + "/auth/callback");
        template["attributes"]!["post.logout.redirect.uris"] = origin + "/?signedout=1";
        var storefront = Environment.GetEnvironmentVariable("WEB_TEST_PHASE6") == "1";
        var catalog = Environment.GetEnvironmentVariable("WEB_TEST_PHASE4") == "1";
        // Only the generated loopback client spans both mobile flows and desktop recovery.
        if (catalog || Environment.GetEnvironmentVariable("WEB_TEST_LINK") == "1") template["attributes"]!["access.token.lifespan"] = "900";
        await stack.AdminMutate(HttpMethod.Post, stack.Realm + "/clients", template);
        await using var db = stack.NewDb();
        var token = await stack.Token(username: "web-owner");
        var otherToken = await stack.Token(username: "web-other");
        var identity = new IdentityKey(stack.Issuer, new JsonWebToken(token).Subject);
        var grants = new List<StoreMember>();
        for (var i = 0; i < 21; i++) grants.Add(await StoreTestData.Seed(db, identity));
        var foreign = await StoreTestData.Seed(db, new(stack.Issuer, new JsonWebToken(otherToken).Subject));
        var setupSubject = new JsonWebToken(await stack.Token(username: "web-setup")).Subject;
        var foreignSlug = (await db.Stores.SingleAsync(s => s.Id == foreign.StoreId)).Slug;
        var first = grants[0];
        // Race independent connections against a separate owned store. The loser must leave no draft.
        var raceStore = grants[1];
        async Task<DraftSaveResult> CreateIdentifier(string field, string code)
        {
            await using var connection = stack.NewDb();
            using var disabled = new PrivateObjects(null,null,null,null,true);
            var studio = new Studio(connection, new UserProfiles(connection, TimeProvider.System), new MockCaptureSuggestions(), disabled);
            return await studio.Save(identity, raceStore.TenantId, raceStore.StoreId, Guid.NewGuid(),
                new SaveDraft(0, "Race mug", false, false, null, [new(field,code)]), default);
        }
        var results = await Task.WhenAll(CreateIdentifier("sellerSku","0007-Test"), CreateIdentifier("sellerSku","0007-TEST"));
        Assert.Single(results, x => x.Saved != null);
        Assert.Single(results, x => x.DuplicateField == "sellerSku");
        Assert.Single(await db.Set<StudioDraft>().Where(d => d.StoreId == raceStore.StoreId).ToListAsync());
        var occupied = await db.Set<StudioFact>().SingleAsync(f => f.StoreId == raceStore.StoreId);
        var rejected = await Assert.ThrowsAsync<Npgsql.PostgresException>(() =>
            db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO "StudioDrafts" ("TenantId","StoreId","Id","Name","Revision","Confirmed")
                VALUES ({raceStore.TenantId},{raceStore.StoreId},{Guid.Empty},'Test',1,false);
                INSERT INTO "StudioFacts" ("TenantId","StoreId","DraftId","Field","Value","Source")
                VALUES ({raceStore.TenantId},{raceStore.StoreId},{Guid.Empty},'sellerSku','0007-test','UserEntered');
                """));
        Assert.Equal("UX_StudioFacts_StoreSku",rejected.ConstraintName);
        Assert.Equal("0007-TEST",occupied.Value.ToUpperInvariant());
        var gtins = await Task.WhenAll(CreateIdentifier("gtin","036000291452"), CreateIdentifier("gtin","00036000291452"));
        Assert.Single(gtins, result => result.Saved != null);
        Assert.Single(gtins, result => result.DuplicateField == "gtin");
        Assert.Equal(2, await db.Set<StudioDraft>().CountAsync(d => d.StoreId == raceStore.StoreId));
        async Task<string?> InvalidInsert(string value)
        {
            var failure = await Assert.ThrowsAsync<Npgsql.PostgresException>(() =>
                db.Database.ExecuteSqlInterpolatedAsync($"""
                    INSERT INTO "StudioFacts" ("TenantId","StoreId","DraftId","Field","Value","Source")
                    VALUES ({raceStore.TenantId},{raceStore.StoreId},{occupied.DraftId},'gtin',{value},'UserEntered')
                    """));
            return failure.ConstraintName;
        }
        Assert.Equal("CK_StudioFacts_Gtin", await InvalidInsert("036000291453"));
        Assert.Equal("UX_StudioFacts_StoreGtin", await InvalidInsert("0036000291452"));
        for (var index = 0; index < 13; index++)
        {
            var galleryDraft = new StudioDraft
            {
                TenantId = first.TenantId, StoreId = first.StoreId, Id = Guid.NewGuid(), Revision = 1,
                Name = $"Gallery mug {index:D2}", Confirmed = index % 2 == 0, Capture = index == 0 ? new byte[196608] : null
            };
            if (index == 12)
                foreach (var field in new[] { "brand", "category", "model", "description", "sellerSku" })
                    galleryDraft.Facts.Add(new StudioFact
                    {
                        Field = field, Value = "private-gallery-value", Source = Provenance.UserConfirmed
                    });
            db.Add(galleryDraft);
        }
        await db.SaveChangesAsync();
        Assert.True(StoreConfigurationInput.TryCreate("private-description-web-marker", "SG", "SGD", "en", "private-policy-web-marker", null, null, out var input));
        Assert.Null((await new StoreConfigurations(db, new UserProfiles(db, TimeProvider.System), TimeProvider.System).ReplaceAsync(identity, first.TenantId, first.StoreId, 0, input, default)).Error);
        if (storefront) await PreviewAcceptance.Prepare(stack, grants[2], token, otherToken);
        var realm = storefront && Environment.GetEnvironmentVariable("WEB_TEST_LINK") == "1"
            ? "merchora-customer-test-" + Guid.NewGuid().ToString("N")[..16] : null;
        await using var link = realm == null ? null : await CustomerLink.Start(stack,identity,grants[2],realm);
        var directory = Path.Combine(root, ".artifacts", "seller-web-live", Guid.NewGuid().ToString("N"));
        var start = new ProcessStartInfo("node") { WorkingDirectory = web, UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, RedirectStandardInput = true };
        start.ArgumentList.Add("tests/live-browser.mjs");
        var originals = Environment.GetEnvironmentVariable("MERCHORA_LIVE_MEDIA_ENDPOINT") != null;
        start.Environment["WEB_TEST_ORIGINALS"] = originals ? "1" : "0";
        foreach (var key in start.Environment.Keys.Where(k => k.StartsWith("MERCHORA_LIVE_", StringComparison.Ordinal)).ToArray()) start.Environment.Remove(key);
        foreach (var pair in new Dictionary<string,string> {
            ["WEB_TEST_ORIGIN"] = origin, ["WEB_TEST_API"] = stack.Bases[1], ["WEB_TEST_ISSUER"] = stack.Issuer,
            ["WEB_TEST_CLIENT"] = "seller-web-integration", ["WEB_TEST_SECRET"] = secret, ["WEB_TEST_PASSWORD"] = stack.FixturePassword,
            ["WEB_TEST_DIRECTORY"] = directory, ["WEB_TEST_STORE"] = JsonSerializer.Serialize(new { tenantId = first.TenantId, storeId = first.StoreId, skuStoreId = raceStore.StoreId, previewTenant = grants[2].TenantId, previewStore = grants[2].StoreId, foreignTenantId = foreign.TenantId, foreignStoreId = foreign.StoreId, foreignSlug }) }) start.Environment[pair.Key] = pair.Value;
        var linkPassed = false;
        var previewPassed = false;
        var passed = false;
        var android = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WEB_TEST_ANDROID_PORT"));
        var androidPassed = false;
        var catalogPassed = false;
        start.Environment.Remove("WEB_TEST_LINK_REALM");
        if (realm != null) start.Environment["WEB_TEST_LINK_REALM"] = realm;
        using var process = Process.Start(start)!;
        var errors = process.StandardError.ReadToEndAsync();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(catalog || realm != null ? 720 : android || storefront ? 330 : 165));
        try
        {
            while (await process.StandardOutput.ReadLineAsync(timeout.Token) is { } line)
            {
                switch (line)
                {
                    case "WEB_LINK_PASSED": linkPassed = true; break;
                    case "WEB_STOREFRONT": previewPassed = true; break;
                    case "WEB_ANDROID_PHOTOS": androidPassed = true; break;
                    case "WEB_ANDROID_CATALOG": catalogPassed = true; break;
                    case "WEB_OUTAGE": stack.SetDatabaseAvailable(false); await process.StandardInput.WriteLineAsync("continue"); break;
                    case "WEB_RECOVER": stack.SetDatabaseAvailable(true); await process.StandardInput.WriteLineAsync("continue"); break;
                    case "WEB_GALLERY_CHANGE":
                        var selection = await db.Set<StudioDraft>().AsNoTracking().Where(d => d.StoreId == first.StoreId)
                            .OrderBy(d => d.Name).ToArrayAsync();
                        Assert.Equal(13, selection.Length);
                        var reviewedFacts = await db.Set<StudioFact>().AsNoTracking().Where(f => f.StoreId == first.StoreId).ToListAsync();
                        Assert.Equal(5, reviewedFacts.Count);
                        Assert.All(reviewedFacts, f => {
                            Assert.Equal(Provenance.UserConfirmed, f.Source);
                            Assert.Equal("private-gallery-value", f.Value);
                        });
                        for (var index = 0; index < selection.Length; index++)
                        {
                            Assert.Equal($"Gallery mug {index:D2}", selection[index].Name);
                            Assert.Equal(index % 2 == 0, selection[index].Confirmed);
                            Assert.Equal(1, selection[index].Revision);
                        }
                        await db.Set<StudioDraft>().Where(d => d.StoreId == first.StoreId && d.Id == selection[0].Id)
                            .ExecuteUpdateAsync(set => set.SetProperty(d => d.Revision, 2));
                        await process.StandardInput.WriteLineAsync("continue"); break;
                    case "WEB_REVOKE": db.Remove(first); await db.SaveChangesAsync(); await process.StandardInput.WriteLineAsync("continue"); break;
                    case "WEB_SETUP_READONLY":
                        Assert.False(await db.UserProfiles.AnyAsync(p => p.Issuer == stack.Issuer && p.Subject == setupSubject));
                        await process.StandardInput.WriteLineAsync("continue"); break;
                    case "WEB_SETUP_ONBOARDED":
                        var setupProfile = await db.UserProfiles.SingleAsync(p => p.Issuer == stack.Issuer && p.Subject == setupSubject);
                        var setupSeller = await db.SellerProfiles.SingleAsync(s => s.UserProfileId == setupProfile.Id);
                        Assert.Equal(SellerVerificationStatus.PendingVerification, setupSeller.VerificationStatus);
                        var setupTenant = await db.Tenants.SingleAsync(t => t.SellerProfileId == setupSeller.Id);
                        Assert.Single(await db.TenantMembers.Where(m => m.TenantId == setupTenant.Id && m.UserProfileId == setupProfile.Id).ToListAsync());
                        Assert.False(await db.Stores.AnyAsync(s => s.TenantId == setupTenant.Id));
                        await process.StandardInput.WriteLineAsync("continue"); break;
                    case "WEB_SETUP_CONFLICT":
                        var setupStore = await db.Stores.SingleAsync(s => s.Slug == "browser-setup-store");
                        Assert.Equal(StorePublicationStatus.Unpublished, setupStore.PublicationStatus);
                        Assert.Single(await db.Stores.Where(s => s.TenantId == setupStore.TenantId).ToListAsync());
                        var draft = await db.Set<StudioDraft>().AsNoTracking().SingleAsync(d => d.StoreId == setupStore.Id);
                        Assert.Equal(setupStore.TenantId, draft.TenantId);
                        Assert.Equal("Updated mug", draft.Name);
                        Assert.Equal(2, draft.Revision);
                        Assert.False(draft.Confirmed);
                        Assert.Equal(196608, draft.Capture?.Length);
                        var facts = await db.Set<StudioFact>().AsNoTracking().Where(f => f.TenantId == setupStore.TenantId &&
                            f.StoreId == setupStore.Id && f.DraftId == draft.Id).ToDictionaryAsync(f => f.Field);
                        Assert.Equal(11, facts.Count);
                        Assert.Equal(("350 g", Provenance.UserConfirmed), (facts["weight"].Value, facts["weight"].Source));
                        var events = await db.Set<StudioEvidence>().AsNoTracking().Where(e => e.DraftId == draft.Id).ToListAsync();
                        Assert.Contains(events,e => e.Field == "care" && e.Confirmed && e.Evidence == "Printed base");
                        Assert.Contains(events,e => e.Field == "gtin" && e.Origin == "Barcode" && e.Confirmed);
                        await Assert.ThrowsAsync<Npgsql.PostgresException>(() => db.Database.ExecuteSqlInterpolatedAsync(
                            $"DELETE FROM \"StudioEvidence\" WHERE \"DraftId\" = {draft.Id}"));
                        Assert.Equal(("036000291452", Provenance.UserConfirmed), (facts["gtin"].Value, facts["gtin"].Source));
                        Assert.Equal(("001-Cup", Provenance.UserConfirmed), (facts["sellerSku"].Value, facts["sellerSku"].Source));
                        Assert.Equal(("M-002", Provenance.UserEntered), (facts["manufacturerSku"].Value, facts["manufacturerSku"].Source));
                        Assert.Equal(("Revised brand", Provenance.UserEntered), (facts["brand"].Value, facts["brand"].Source));
                        Assert.Equal(("Kitchen", Provenance.UserConfirmed), (facts["category"].Value, facts["category"].Source));
                        Assert.Equal(("M02", Provenance.UserEntered), (facts["model"].Value, facts["model"].Source));
                        Assert.Equal(("First line\nSecond line", Provenance.UserConfirmed), (facts["description"].Value, facts["description"].Source));
                        if (originals)
                        {
                            var synced = await db.Set<StudioDraft>().AsNoTracking()
                                .SingleAsync(d => d.StoreId == raceStore.StoreId && d.Name == "Offline test cup");
                            Assert.Equal(2, synced.Revision);
                            Assert.Equal(1, synced.PrimaryPhoto);
                            Assert.Equal(2, await db.Set<StudioAngle>().CountAsync(a => a.DraftId == synced.Id && a.Pending == null));
                            Assert.False(await db.Set<StudioBlock>().AnyAsync(b => b.DraftId == synced.Id));
                            Assert.Equal(2, await db.Set<StudioReceipt>().CountAsync(r => r.DraftId == synced.Id));
                            var binding = await db.Set<StudioOriginal>().SingleAsync(o => o.DraftId == draft.Id);
                            Assert.Equal(setupStore.TenantId, binding.TenantId);
                            Assert.Equal(setupStore.Id, binding.StoreId);
                            Assert.Equal("image/png", binding.Type);
                            using var anonymous = new HttpClient();
                            var address = LiveStack.Required("MERCHORA_LIVE_MEDIA_ENDPOINT") + "/" +
                                LiveStack.Required("MERCHORA_LIVE_MEDIA_BUCKET") + $"/studio/originals/{binding.ObjectId:N}";
                            Assert.Equal(HttpStatusCode.Forbidden, (await anonymous.GetAsync(address)).StatusCode);
                            await Assert.ThrowsAsync<Npgsql.PostgresException>(() => db.Database.ExecuteSqlInterpolatedAsync(
                                $"UPDATE \"StudioOriginals\" SET \"Length\" = 1 WHERE \"DraftId\" = {draft.Id}"));
                        }
                        var initialGrant = await db.StoreMembers.SingleAsync(m => m.StoreId == setupStore.Id);
                        Assert.True(initialGrant.CanEditProducts); Assert.True(initialGrant.CanApproveProducts);
                        var saved = await db.StoreConfigurations.AsNoTracking().SingleAsync(c => c.StoreId == setupStore.Id);
                        Assert.Equal(1, saved.Revision); Assert.Equal("First saved settings", saved.Description);
                        await process.StandardInput.WriteLineAsync("continue"); break;
                    case "WEB_SETUP_REVOKE":
                        var target = await db.Stores.SingleAsync(s => s.Slug == "browser-setup-store");
                        var savedSettings = await db.StoreConfigurations.AsNoTracking().SingleAsync(c => c.StoreId == target.Id);
                        Assert.Equal(3, savedSettings.Revision); Assert.Equal("", savedSettings.Description);
                        db.Remove(await db.StoreMembers.SingleAsync(m => m.StoreId == target.Id)); await db.SaveChangesAsync();
                        await process.StandardInput.WriteLineAsync("continue"); break;
                    case "WEB_SETUP_FINISHED":
                        var completed = await db.Stores.SingleAsync(s => s.Slug == "browser-setup-store");
                        Assert.False(await db.StoreMembers.AnyAsync(m => m.StoreId == completed.Id));
                        Assert.Equal(3, (await db.StoreConfigurations.AsNoTracking().SingleAsync(c => c.StoreId == completed.Id)).Revision);
                        Assert.Equal(StorePublicationStatus.Unpublished, completed.PublicationStatus);
                        await process.StandardInput.WriteLineAsync("continue"); break;
                    default: passed |= line.StartsWith("Seller web Chromium checks passed", StringComparison.Ordinal); break;
                }
            }
            await process.WaitForExitAsync(timeout.Token);
            // Driver emits only a fixed phase label on failure; never print raw browser/network diagnostics.
            var safeError = (await errors).Split('\n').FirstOrDefault(line => line.StartsWith("Seller web Chromium check failed at:", StringComparison.Ordinal));
            Assert.True(process.ExitCode == 0 && passed, safeError ?? "Seller web Chromium test did not finish successfully.");
            if (realm != null) Assert.True(linkPassed,"Missing Customer handoff.");
            if (storefront) Assert.True(previewPassed, "Missing storefront acceptance.");
            if (android) Assert.True(androidPassed, "Missing Android Photo Studio acceptance.");
            if (catalog) Assert.True(catalogPassed, "Missing Android private catalog acceptance.");
        }
        finally { stack.SetDatabaseAvailable(true); if (!process.HasExited) { process.Kill(entireProcessTree: true); await process.WaitForExitAsync(); } }
    }
}
