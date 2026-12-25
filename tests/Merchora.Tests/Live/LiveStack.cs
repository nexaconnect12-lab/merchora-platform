using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Merchora.Infrastructure;
using Merchora.IdentitySetup;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Npgsql;
using Xunit;

namespace Merchora.Tests.Live;

public sealed class LiveFactAttribute : FactAttribute
{
    public LiveFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("MERCHORA_LIVE_TESTS") != "1")
            Skip = "Opt-in local integration suite: run scripts/test-live.ps1.";
    }
}

// Only temporary, generated resources are mutated. Public realms, app clients and running hosts are untouched.
public sealed class LiveStack : IAsyncLifetime
{
    private const string Callback = "http://127.0.0.1:49999/integration-callback";
    private readonly string suffix = Guid.NewGuid().ToString("N");
    private readonly HttpClient admin = new() { Timeout = TimeSpan.FromSeconds(20) };
    private readonly List<string> createdRealms = [];
    private readonly List<OwnedHost> hosts = [];
    private string schema = "";
    private bool schemaCreated;
    private string adminRefreshToken = "";
    private DateTimeOffset adminExpiresAt;
    private string userPassword = "";
    private string connectionString = "";
    private string keycloak = "";
    private TcpRelay? databaseRelay;
    public string Realm { get; private set; } = "";
    public string OtherRealm { get; private set; } = "";
    public string Issuer => $"{keycloak}/realms/{Realm}";
    public string MemberSubject { get; private set; } = "";
    internal string FixturePassword => userPassword;
    public HttpClient Http { get; } = new(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(15) };
    public IReadOnlyList<string> Bases { get; private set; } = [];

    public async Task InitializeAsync()
    {
        if (Environment.GetEnvironmentVariable("MERCHORA_LIVE_TESTS") != "1") return;
        try
        {
            keycloak = Required("MERCHORA_LIVE_KEYCLOAK").TrimEnd('/');
            if (!Uri.TryCreate(keycloak, UriKind.Absolute, out var uri) || !uri.IsLoopback || uri.Scheme != "http")
                throw new InvalidOperationException("Live tests require an HTTP loopback Keycloak server.");
            var settings = new NpgsqlConnectionStringBuilder(Required("MERCHORA_LIVE_DATABASE"));
            if (settings.Host is not ("127.0.0.1" or "localhost") || settings.IncludeErrorDetail || settings.LogParameters)
                throw new InvalidOperationException("Live tests require a loopback database without sensitive error/parameter logging.");

            schema = $"merchora_it_{suffix}";
            Realm = $"merchora-integration-{suffix}";
            OtherRealm = Realm + "-other";
            userPassword = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            using (var response = await Http.PostAsync($"{keycloak}/realms/master/protocol/openid-connect/token", Form(new()
            {
                ["grant_type"] = "password", ["client_id"] = "admin-cli",
                ["username"] = Required("MERCHORA_LIVE_ADMIN"), ["password"] = Required("MERCHORA_LIVE_ADMIN_PASSWORD")
            })))
            {
                await RequireStatus(response, HttpStatusCode.OK, "local bootstrap authentication");
                var tokens = await ReadJson(response);
                admin.DefaultRequestHeaders.Authorization = new("Bearer", tokens["access_token"]!.GetValue<string>());
                adminRefreshToken = tokens["refresh_token"]!.GetValue<string>();
                adminExpiresAt = DateTimeOffset.UtcNow.AddSeconds(tokens["expires_in"]!.GetValue<int>());
            }

            await CreateRealm(Realm);
            await CreateRealm(OtherRealm);
            using (var response = await admin.GetAsync($"{keycloak}/admin/realms/{Realm}/users?username=member&exact=true"))
            {
                await RequireStatus(response, HttpStatusCode.OK, "test user lookup");
                MemberSubject = (await ReadJson(response))[0]!["id"]!.GetValue<string>();
            }

            await using (var connection = new NpgsqlConnection(settings.ConnectionString))
            {
                await connection.OpenAsync();
                await using var command = new NpgsqlCommand($"CREATE SCHEMA \"{schema}\"", connection);
                await command.ExecuteNonQueryAsync();
                schemaCreated = true;
            }
            settings.SearchPath = schema;
            connectionString = settings.ConnectionString;
            await using (var db = NewDb()) await db.Database.MigrateAsync();

            databaseRelay = new TcpRelay(settings.Port);
            var apiSettings = new NpgsqlConnectionStringBuilder(connectionString) { Port = databaseRelay.Port, Timeout = 2, CommandTimeout = 2 };
            var environment = new Dictionary<string,string>
            {
                ["ConnectionStrings__Platform"] = apiSettings.ConnectionString, ["Identity__Authority"] = Issuer
            };
            if (Environment.GetEnvironmentVariable("MERCHORA_LIVE_MEDIA_ENDPOINT") is { } endpoint)
            {
                if (!Regex.IsMatch(endpoint, @"\Ahttp://127\.0\.0\.1:\d+\z")) throw new InvalidOperationException();
                environment["StudioStorage__Endpoint"] = endpoint;
                environment["StudioStorage__Bucket"] = Required("MERCHORA_LIVE_MEDIA_BUCKET");
                environment["StudioStorage__AccessKey"] = Required("MERCHORA_LIVE_MEDIA_ACCESS");
                environment["StudioStorage__SecretKey"] = Required("MERCHORA_LIVE_MEDIA_SECRET");
            }
            var api = await OwnedHost.Start(Required("MERCHORA_LIVE_API_DLL"), environment);
            hosts.Add(api);
            var gateway = await OwnedHost.Start(Required("MERCHORA_LIVE_GATEWAY_DLL"), new()
            {
                ["ReverseProxy__Clusters__platform__Destinations__local__Address"] = api.Address
            });
            hosts.Add(gateway);
            Bases = [api.Address, gateway.Address];
            // Listening is not readiness: fresh JIT, database and issuer metadata may still warm up.
            // Retry only startup 503s; the existing outage assertions remain strict.
            var readinessDeadline = DateTime.UtcNow.AddSeconds(30);
            while (true)
            {
                using var ready = await Http.GetAsync(api.Address + "/health/ready");
                if (ready.StatusCode == HttpStatusCode.OK) break;
                if (ready.StatusCode != HttpStatusCode.ServiceUnavailable || DateTime.UtcNow >= readinessDeadline)
                    await RequireStatus(ready, HttpStatusCode.OK, "isolated API database readiness");
                await Task.Delay(250);
            }
        }
        catch
        {
            await DisposeAsync();
            throw;
        }
    }

    public PlatformDbContext NewDb() => new(new DbContextOptionsBuilder<PlatformDbContext>()
        .UseNpgsql(connectionString, options => options.MigrationsHistoryTable("__EFMigrationsHistory", schema)).Options);

    private async Task CreateRealm(string realm, bool legacy = false)
    {
        await RefreshAdminIfNeeded();
        // Exercise the shipped realm/audience configuration rather than recreating its security settings.
        var root = Required("MERCHORA_LIVE_REPO_ROOT");
        var document = JsonNode.Parse(await File.ReadAllTextAsync(Path.Combine(root, "infrastructure/keycloak/merchora-realm.json")))!;
        document["realm"] = realm;
        document["registrationAllowed"] = false;
        // Generated fixture identities keep their own HTTP loopback issuer even when
        // the shared development realm uses its reviewed HTTPS frontend.
        document["attributes"] ??= new JsonObject();
        document["attributes"]!["frontendUrl"] = keycloak;
        if (legacy)
        {
            document["clientScopes"] = new JsonArray(document["clientScopes"]!.AsArray()
                .Where(scope => scope!["name"]!.GetValue<string>() == "merchora-api-audience").Select(scope => scope!.DeepClone()).ToArray());
            foreach (var client in document["clients"]!.AsArray().Where(client => client!["defaultClientScopes"] != null))
                client!["defaultClientScopes"] = new JsonArray("profile", "email", "merchora-api-audience");
        }
        document["users"] = new JsonArray(new[] { "member", "stranger", "onboarding-owner", "onboarding-other", "store-owner", "store-other", "profile-other", "config-owner", "config-other", "discovery-owner", "discovery-other", "web-owner", "web-other", "web-setup", "mobile-owner", "mobile-other", "mobile-setup" }.Select(name => (JsonNode)new JsonObject
        {
            ["username"] = name, ["enabled"] = true, ["emailVerified"] = true,
            ["email"] = $"{name}@integration.invalid", ["firstName"] = "Integration", ["lastName"] = "Test",
            ["credentials"] = new JsonArray(new JsonObject { ["type"] = "password", ["value"] = userPassword, ["temporary"] = false })
        }).ToArray());
        foreach (var (client, audience, lifespan, source) in new[]
        {
            ("pkce", true, 300, "merchora-seller-mobile"),
            ("customer-pkce", true, 300, "merchora-customer-mobile"),
            ("no-audience", false, 300, "merchora-seller-mobile"),
            ("short-lived", true, 1, "merchora-seller-mobile")
        })
        {
            // Inherit the actual Seller mobile client's scopes and PKCE/grant settings, so tests
            // catch import regressions rather than masking them with a separately configured client.
            var testClient = document["clients"]!.AsArray().Single(node =>
                node!["clientId"]!.GetValue<string>() == source)!.DeepClone();
            testClient["clientId"] = client;
            testClient["enabled"] = true;
            testClient["redirectUris"] = new JsonArray(Callback);
            testClient["attributes"]!["access.token.lifespan"] = lifespan.ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (!audience) testClient["defaultClientScopes"] = new JsonArray(testClient["defaultClientScopes"]!.AsArray()
                .Where(scope => scope!.GetValue<string>() != "merchora-api-audience").Select(scope => scope!.DeepClone()).ToArray());
            document["clients"]!.AsArray().Add(testClient);
        }
        using var response = await admin.PostAsJsonAsync($"{keycloak}/admin/realms", document);
        await RequireStatus(response, HttpStatusCode.Created, "isolated realm creation");
        createdRealms.Add(realm);
    }

    public async Task<(string Code, string Verifier)> Authorize(string client = "pkce", string username = "member", string? realm = null)
    {
        realm ??= Realm;
        var verifier = Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(48));
        var state = Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(32));
        var url = AuthorizationUrl(realm, client, state, Base64UrlEncoder.Encode(SHA256.HashData(Encoding.ASCII.GetBytes(verifier))));
        var cookies = new CookieContainer();
        using var browser = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = true, CookieContainer = cookies }) { Timeout = TimeSpan.FromSeconds(20) };
        using var login = await browser.GetAsync(url);
        await RequireStatus(login, HttpStatusCode.OK, "authorization login form");
        var html = await login.Content.ReadAsStringAsync();
        var match = Regex.Match(html, "<form\\b[^>]*\\baction=\"([^\"]+)\"", RegexOptions.IgnoreCase, TimeSpan.FromSeconds(1));
        if (!match.Success) throw new InvalidOperationException("Keycloak did not return the expected login form.");
        var action = new Uri(WebUtility.HtmlDecode(match.Groups[1].Value));
        if (action.GetLeftPart(UriPartial.Authority) != new Uri(keycloak).GetLeftPart(UriPartial.Authority) ||
            !action.AbsolutePath.StartsWith($"/realms/{realm}/login-actions/", StringComparison.Ordinal))
            throw new InvalidOperationException("Refusing to send test credentials outside the isolated Keycloak login action.");
        using var submission = new HttpRequestMessage(HttpMethod.Post, action)
        {
            Content = Form(new() { ["username"] = username, ["password"] = userPassword })
        };
        // Simulate browsers' Secure-cookie exception for localhost, which HttpClient lacks.
        // Never apply it to a non-localhost origin, a different realm, or a followed redirect.
        if (action.Scheme == "http" && action.Host == "localhost" && login.Headers.TryGetValues("Set-Cookie", out var cookieHeaders))
        {
            var secureView = new UriBuilder(action) { Scheme = "https" }.Uri;
            foreach (var cookie in cookieHeaders) cookies.SetCookies(secureView, cookie);
            submission.Headers.Add("Cookie", cookies.GetCookieHeader(secureView));
        }
        using var submitted = await browser.SendAsync(submission);
        if (submitted.StatusCode != HttpStatusCode.Found)
        {
            var page = await submitted.Content.ReadAsStringAsync();
            var reason = new[] { "Cookie not found", "Invalid username", "Invalid code", "Unexpected error", "expired", "SSL required" }
                .FirstOrDefault(label => page.Contains(label, StringComparison.OrdinalIgnoreCase)) ?? "unclassified login rejection";
            throw new InvalidOperationException($"Keycloak login rejected: {reason}; HTTP {(int)submitted.StatusCode}.");
        }
        await RequireStatus(submitted, HttpStatusCode.Found, "authorization code redirect");
        var location = submitted.Headers.Location ?? throw new InvalidOperationException("Missing authorization redirect.");
        if (location.GetLeftPart(UriPartial.Path) != Callback) throw new InvalidOperationException("Unexpected authorization callback.");
        var query = QueryHelpers.ParseQuery(location.Query);
        if (query["state"].ToString() != state || !query.ContainsKey("code")) throw new InvalidOperationException("Invalid authorization callback state/code.");
        return (query["code"].ToString(), verifier);
    }

    public string AuthorizationUrl(string realm, string client, string state, string? challenge)
    {
        var query = new Dictionary<string, string?>
        {
            ["client_id"] = client, ["response_type"] = "code", ["scope"] = "openid",
            ["redirect_uri"] = Callback, ["state"] = state, ["nonce"] = Guid.NewGuid().ToString("N")
        };
        if (challenge != null) { query["code_challenge"] = challenge; query["code_challenge_method"] = "S256"; }
        return QueryHelpers.AddQueryString($"{keycloak}/realms/{realm}/protocol/openid-connect/auth", query);
    }

    public Task<HttpResponseMessage> Exchange(string code, string verifier, string client = "pkce", string? realm = null)
        => Http.PostAsync($"{keycloak}/realms/{realm ?? Realm}/protocol/openid-connect/token", Form(new()
        {
            ["grant_type"] = "authorization_code", ["client_id"] = client,
            ["redirect_uri"] = Callback, ["code"] = code, ["code_verifier"] = verifier
        }));

    public async Task<string> Token(string client = "pkce", string username = "member", string? realm = null)
    {
        var authorization = await Authorize(client, username, realm);
        using var response = await Exchange(authorization.Code, authorization.Verifier, client, realm);
        await RequireStatus(response, HttpStatusCode.OK, "PKCE token exchange");
        return (await ReadJson(response))["access_token"]!.GetValue<string>();
    }

    public async Task CheckBoth(Guid tenant, Guid store, string? token, HttpStatusCode expected)
    {
        foreach (var address in Bases)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, $"{address}/api/tenants/{tenant}/stores/{store}/studio/access");
            if (token != null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            using var response = await Http.SendAsync(request);
            // Status-only diagnostics: never include tokens, authorization codes, passwords or response bodies.
            await RequireStatus(response, expected, address == Bases[0] ? "direct API authorization" : "YARP authorization");
        }
    }

    public async Task<JsonNode> AdminGet(string path)
    {
        await RefreshAdminIfNeeded();
        using var response = await admin.GetAsync($"{keycloak}/admin/realms/{path}");
        await RequireStatus(response, HttpStatusCode.OK, "realm configuration inspection");
        return await ReadJson(response);
    }

    public async Task<string> CreateLegacyRealm()
    {
        var name = Realm + "-upgrade";
        await CreateRealm(name, legacy: true);
        return name;
    }

    public async Task<UpgradeResult> Upgrade(string realm, bool apply)
    {
        await RefreshAdminIfNeeded();
        var root = Required("MERCHORA_LIVE_REPO_ROOT");
        var template = JsonNode.Parse(await File.ReadAllTextAsync(Path.Combine(root, "infrastructure/keycloak/merchora-realm.json")))!;
        return await new RealmScopeUpgrader(admin, keycloak, realm, template).RunAsync(apply);
    }

    public async Task AdminMutate(HttpMethod method, string path, JsonNode? body = null)
    {
        if (!createdRealms.Contains(path.Split('/')[0])) throw new InvalidOperationException("Test mutations require an owned generated realm.");
        await RefreshAdminIfNeeded();
        using var request = new HttpRequestMessage(method, $"{keycloak}/admin/realms/{path}");
        if (body != null) request.Content = JsonContent.Create(body);
        using var response = await admin.SendAsync(request);
        await RequireStatus(response, method == HttpMethod.Post ? HttpStatusCode.Created : HttpStatusCode.NoContent, "isolated realm mutation");
    }

    public void SetDatabaseAvailable(bool available) => databaseRelay!.SetAvailable(available);

    public async Task ExecuteSchemaSql(string sql)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    public async Task<OwnedHost> StartReadinessHost(string authority)
    {
        var host = await OwnedHost.Start(Required("MERCHORA_LIVE_API_DLL"), new()
        {
            ["ConnectionStrings__Platform"] = connectionString, ["Identity__Authority"] = authority
        });
        hosts.Add(host);
        return host;
    }

    public async Task DisposeAsync()
    {
        var failures = new List<Exception>();
        foreach (var host in hosts.AsEnumerable().Reverse())
            try { await host.DisposeAsync(); } catch (Exception error) { failures.Add(error); }
        hosts.Clear();
        if (databaseRelay != null)
        {
            try { await databaseRelay.DisposeAsync(); } catch (Exception error) { failures.Add(error); }
            databaseRelay = null;
        }
        if (schemaCreated)
        {
            try
            {
                if (schema != $"merchora_it_{suffix}") throw new InvalidOperationException("Unsafe schema cleanup refused.");
                await using var connection = new NpgsqlConnection(connectionString);
                await connection.OpenAsync();
                await using var command = new NpgsqlCommand($"DROP SCHEMA \"{schema}\" CASCADE", connection);
                await command.ExecuteNonQueryAsync();
                schemaCreated = false;
            }
            catch (Exception error) { failures.Add(error); }
        }
        foreach (var realm in createdRealms.AsEnumerable().Reverse())
        {
            try
            {
                if (realm != Realm && realm != OtherRealm && realm != Realm + "-upgrade") throw new InvalidOperationException("Unsafe realm cleanup refused.");
                await RefreshAdminIfNeeded();
                using var response = await admin.DeleteAsync($"{keycloak}/admin/realms/{realm}");
                await RequireStatus(response, HttpStatusCode.NoContent, "isolated realm cleanup");
            }
            catch (Exception error) { failures.Add(error); }
        }
        createdRealms.Clear();
        if (adminRefreshToken.Length > 0)
        {
            try
            {
                using var response = await Http.PostAsync($"{keycloak}/realms/master/protocol/openid-connect/logout",
                    Form(new() { ["client_id"] = "admin-cli", ["refresh_token"] = adminRefreshToken }));
                await RequireStatus(response, HttpStatusCode.NoContent, "bootstrap test-session logout");
            }
            catch (Exception error) { failures.Add(error); }
            adminRefreshToken = "";
        }
        admin.Dispose(); Http.Dispose();
        if (failures.Count > 0) throw new AggregateException("Live-test resource cleanup failed; inspect isolated test resources.", failures);
    }

    public static string Required(string key) => Environment.GetEnvironmentVariable(key)
        ?? throw new InvalidOperationException($"Missing {key}; run scripts/test-live.ps1.");
    private static FormUrlEncodedContent Form(Dictionary<string, string> fields) => new(fields);
    private static async Task<JsonNode> ReadJson(HttpResponseMessage response)
        => JsonNode.Parse(await response.Content.ReadAsStringAsync()) ?? throw new InvalidOperationException("Expected a JSON response.");
    private static Task RequireStatus(HttpResponseMessage response, HttpStatusCode expected, string operation)
    {
        if (response.StatusCode != expected)
            throw new InvalidOperationException($"{operation}: expected {(int)expected}, received {(int)response.StatusCode}.");
        return Task.CompletedTask;
    }
    private async Task RefreshAdminIfNeeded()
    {
        if (DateTimeOffset.UtcNow < adminExpiresAt.AddSeconds(-10)) return;
        using var response = await Http.PostAsync($"{keycloak}/realms/master/protocol/openid-connect/token", Form(new()
        {
            ["grant_type"] = "refresh_token", ["client_id"] = "admin-cli", ["refresh_token"] = adminRefreshToken
        }));
        await RequireStatus(response, HttpStatusCode.OK, "bootstrap test-session refresh");
        var tokens = await ReadJson(response);
        admin.DefaultRequestHeaders.Authorization = new("Bearer", tokens["access_token"]!.GetValue<string>());
        adminRefreshToken = tokens["refresh_token"]!.GetValue<string>();
        adminExpiresAt = DateTimeOffset.UtcNow.AddSeconds(tokens["expires_in"]!.GetValue<int>());
    }
}

public sealed class OwnedHost(Process process, string address) : IAsyncDisposable
{
    public string Address { get; } = address;
    public static async Task<OwnedHost> Start(string dll, Dictionary<string, string> environment)
    {
        var start = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = Path.GetDirectoryName(dll)!, UseShellExecute = false,
            CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true
        };
        start.ArgumentList.Add(dll); start.ArgumentList.Add("--urls"); start.ArgumentList.Add("http://127.0.0.1:0");
        start.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
        start.Environment["DOTNET_ENVIRONMENT"] = "Development";
        start.Environment["Logging__LogLevel__Default"] = "Warning";
        start.Environment["Logging__LogLevel__Microsoft.Hosting.Lifetime"] = "Information";
        foreach (var key in start.Environment.Keys.Where(k => k.StartsWith("StudioStorage__", StringComparison.OrdinalIgnoreCase)).ToArray())
            start.Environment.Remove(key);
        foreach (var pair in environment) start.Environment[pair.Key] = pair.Value;
        // Bootstrap credentials are needed by the fixture only, never by its API/gateway child processes.
        foreach (var key in start.Environment.Keys.Where(key => key.StartsWith("MERCHORA_LIVE_", StringComparison.Ordinal)).ToArray())
            start.Environment.Remove(key);
        var listening = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var child = new Process { StartInfo = start, EnableRaisingEvents = true };
        var started = false;
        child.OutputDataReceived += (_, args) =>
        {
            const string marker = "Now listening on: ";
            if (args.Data?.IndexOf(marker, StringComparison.Ordinal) is int index && index >= 0)
                listening.TrySetResult(args.Data[(index + marker.Length)..].Trim().TrimEnd('/'));
        };
        child.ErrorDataReceived += (_, _) => { }; // Drain without exposing configuration or credentials.
        child.Exited += (_, _) => listening.TrySetException(new InvalidOperationException($"Isolated {Path.GetFileName(dll)} exited before readiness."));
        try
        {
            child.Start(); started = true; child.BeginOutputReadLine(); child.BeginErrorReadLine();
            var address = await listening.Task.WaitAsync(TimeSpan.FromSeconds(30));
            if (!address.StartsWith("http://127.0.0.1:", StringComparison.Ordinal)) throw new InvalidOperationException("Non-loopback test listener refused.");
            return new(child, address);
        }
        catch
        {
            if (started && !child.HasExited) { child.Kill(entireProcessTree: true); await child.WaitForExitAsync(); }
            child.Dispose(); throw;
        }
    }
    public async ValueTask DisposeAsync()
    {
        if (!process.HasExited) { process.Kill(entireProcessTree: true); await process.WaitForExitAsync(); }
        process.Dispose();
    }
}
