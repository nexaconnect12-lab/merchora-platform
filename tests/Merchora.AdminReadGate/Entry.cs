using System.Text.Json;
using Merchora.Tests;
using Merchora.Domain;
using Merchora.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Merchora.AdminReadGate;

internal static class Entry
{
    private sealed record Input(string Issuer, string PublicIssuer, string Client, string Subject, string Ca, string AccessToken, string IdToken, string PublicToken);
    public static async Task<int> Main(string[] args)
    {
        try
        {
            if (args is ["--self-test"])
            {
                await using var local = new AdminReadFactory();
                await AdminReadScenarios.Reads(local, local.Token(), null, null, code => Console.WriteLine("ADMIN_READ_API_STAGE: " + code));
                Console.WriteLine("ADMIN_READ_API_SELF_TEST_PASS"); return 0;
            }
            // stdin only: tokens never appear in arguments, files, logs or diagnostics.
            var line = await Console.In.ReadLineAsync();
            if (line is null || line.Length > 131072) return 1;
            var input = JsonSerializer.Deserialize<Input>(line, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
            if (!input.Issuer.StartsWith("https://localhost:", StringComparison.Ordinal) || !input.Issuer.Contains("/realms/merchora-mfa-admin-", StringComparison.Ordinal) ||
                !input.PublicIssuer.Contains("/realms/merchora-mfa-public-", StringComparison.Ordinal)) return 1;
            await using var factory = new AdminReadFactory { AdminIssuer = input.Issuer, PublicIssuer = input.PublicIssuer,
                ClientId = input.Client, Subject = input.Subject, FixtureCa = Convert.FromBase64String(input.Ca),
                Trace = args is ["--serve"] ? null : code => Console.WriteLine("ADMIN_READ_API_DIAGNOSTIC: " + code) };
            if (args is ["--serve"])
            {
                factory.UseKestrel(options => options.Listen(System.Net.IPAddress.Loopback, 0));
                using var client = factory.CreateClient();
                if (client.BaseAddress is null || !client.BaseAddress.IsLoopback || client.BaseAddress.Scheme != "http") return 1;
                await factory.Change(db => db.Tenants.Where(t => t.SellerProfileId == factory.Visible[0])
                    .ExecuteUpdateAsync(set => set.SetProperty(t => t.BusinessName, "<img src=x onerror=alert(1)>")));
                Console.WriteLine(JsonSerializer.Serialize(new { kind = "ready", origin = client.BaseAddress.GetLeftPart(UriPartial.Authority), visible = factory.Visible, hidden = factory.Hidden }));
                while (await Console.In.ReadLineAsync() is { Length: <= 4096 } command)
                {
                    var value = JsonSerializer.Deserialize<Dictionary<string, string>>(command);
                    if (value?.GetValueOrDefault("command") == "stop") break;
                    switch (value?.GetValueOrDefault("command"))
                    {
                        case "revoke": await factory.Change(db => db.Set<VerificationReviewerGrant>().ExecuteUpdateAsync(set => set.SetProperty(g => g.Active, false))); break;
                        case "restore": await factory.Change(db => db.Set<VerificationReviewerGrant>().ExecuteUpdateAsync(set => set.SetProperty(g => g.Active, true).SetProperty(g => g.Revision, g => g.Revision + 1))); break;
                        case "verify":
                            await factory.Change(async db =>
                            {
                                Assert.Equal(8, await db.UserProfiles.CountAsync()); Assert.Equal(7, await db.SellerProfiles.CountAsync());
                                Assert.Equal(7, await db.Tenants.CountAsync()); Assert.Equal(7, await db.TenantMembers.CountAsync());
                                Assert.Equal(7, await db.Set<SellerVerificationCase>().CountAsync()); Assert.Empty(await db.Set<SellerVerificationEvent>().ToListAsync());
                                Assert.Empty(await db.StoreMembers.ToListAsync()); Assert.Empty(await db.StoreMemberships.ToListAsync());
                                Assert.All(await db.SellerProfiles.ToListAsync(), s => { Assert.Equal(0, s.VerificationRevision); Assert.Equal(SellerVerificationStatus.PendingVerification, s.VerificationStatus); });
                                Assert.Equal(StorePublicationStatus.Unpublished, (await db.Stores.SingleAsync()).PublicationStatus);
                                Assert.Equal("private-admin-policy", (await db.StoreConfigurations.SingleAsync()).DeliveryPolicy);
                            }); break;
                        default: return 1;
                    }
                    Console.WriteLine("{\"kind\":\"ok\"}");
                }
                return 0;
            }
            await AdminReadScenarios.Reads(factory, input.AccessToken, input.IdToken, input.PublicToken, code => Console.WriteLine("ADMIN_READ_API_STAGE: " + code));
            Console.WriteLine("ADMIN_READ_API_PASS"); return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine("ADMIN_READ_API_DIAGNOSTIC: " + (error is FileNotFoundException ? "missing-host-artifact" :
                error is IOException ? "host-io" : error is ArgumentException ? "argument" : error is InvalidOperationException ? "host-configuration" :
                error is Xunit.Sdk.XunitException ? "assertion" : "fixture-operation"));
            Console.Error.WriteLine("ADMIN_READ_API_FAILED"); return 1;
        }
    }
}
