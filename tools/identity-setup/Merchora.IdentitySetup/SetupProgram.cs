using System.Net.Http.Headers;
using System.Text.Json.Nodes;

namespace Merchora.IdentitySetup;

internal static class SetupProgram
{
    public static async Task<int> Main(string[] args)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromMinutes(2));
        var ct = deadline.Token;
        using var http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(15) };
        const string server = "http://localhost:8080";
        string? refresh = null;
        try
        {
            using var login = await http.PostAsync(server + "/realms/master/protocol/openid-connect/token", new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "password", ["client_id"] = "admin-cli",
                ["username"] = Required("MERCHORA_SETUP_ADMIN"), ["password"] = Required("MERCHORA_SETUP_ADMIN_PASSWORD")
            }), ct);
            if (!login.IsSuccessStatusCode) throw new InvalidOperationException("Local bootstrap authentication failed.");
            var tokens = JsonNode.Parse(await login.Content.ReadAsStringAsync(ct))!;
            refresh = tokens["refresh_token"]!.GetValue<string>();
            http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens["access_token"]!.GetValue<string>());
            var template = JsonNode.Parse(await File.ReadAllTextAsync(Required("MERCHORA_SETUP_TEMPLATE"), ct))!;
            var result = await new RealmScopeUpgrader(http, server, "merchora", template).RunAsync(args.Contains("--apply"), ct);
            Console.WriteLine($"{(args.Contains("--apply") ? "Applied" : "Planned")}: {result.ScopesCreated} scopes, {result.MappersCreated} mappers, {result.LinksCreated} default links. App clients remain disabled.");
            return 0;
        }
        catch (Exception error) when (error is InvalidOperationException or HttpRequestException or OperationCanceledException or System.Text.Json.JsonException)
        {
            // Deliberately omit exception bodies/URLs to keep bootstrap data out of logs.
            Console.Error.WriteLine(error is InvalidOperationException ? error.Message : "Local scope upgrade could not complete; review readiness and rerun safely.");
            return 1;
        }
        finally
        {
            if (refresh != null)
            {
                using var logoutDeadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                try
                {
                    using var logout = await http.PostAsync(server + "/realms/master/protocol/openid-connect/logout",
                        new FormUrlEncodedContent(new Dictionary<string, string> { ["client_id"] = "admin-cli", ["refresh_token"] = refresh }), logoutDeadline.Token);
                    if (!logout.IsSuccessStatusCode) Console.Error.WriteLine("Bootstrap session logout failed; let the local session expire or close it manually.");
                }
                catch (Exception error) when (error is HttpRequestException or OperationCanceledException)
                { Console.Error.WriteLine("Bootstrap session logout unavailable; let the local session expire or close it manually."); }
            }
        }
    }
    private static string Required(string name) => Environment.GetEnvironmentVariable(name) ?? throw new InvalidOperationException($"Missing {name}; use scripts/upgrade-keycloak-scopes.ps1.");
}
