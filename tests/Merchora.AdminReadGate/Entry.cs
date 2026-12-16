using System.Text.Json;
using Merchora.Tests;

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
                Trace = code => Console.WriteLine("ADMIN_READ_API_DIAGNOSTIC: " + code) };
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
