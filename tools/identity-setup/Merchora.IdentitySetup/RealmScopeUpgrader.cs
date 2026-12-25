using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Merchora.IdentitySetup;

public sealed record UpgradeResult(int ScopesCreated, int MappersCreated, int LinksCreated)
{
    public int Changes => ScopesCreated + MappersCreated + LinksCreated;
}

// Development-only additive migration. There are deliberately no update/delete operations here.
public sealed class RealmScopeUpgrader(HttpClient admin, string server, string realm, JsonNode template)
{
    private static readonly string[] RequiredScopes = ["basic", "profile", "email", "merchora-api-audience"];
    private static readonly string[] Apps = ["customer", "seller", "studio"];
    private string Base => $"{server.TrimEnd('/')}/admin/realms/{realm}";

    public async Task<UpgradeResult> RunAsync(bool apply, CancellationToken ct = default)
    {
        if (!Uri.TryCreate(server, UriKind.Absolute, out var uri) || !uri.IsLoopback || uri.Scheme != "http" ||
            uri.UserInfo.Length > 0 || uri.AbsolutePath != "/" || uri.Query.Length > 0 || uri.Fragment.Length > 0 ||
            (realm != "merchora" && !Regex.IsMatch(realm, "^merchora-integration-[a-f0-9]{32}(?:-other|-upgrade)?$", RegexOptions.CultureInvariant)))
            throw new InvalidOperationException("Scope upgrade is restricted to the local Merchora development or generated test realms.");

        var desiredScopes = template["clientScopes"]!.AsArray().Where(node => RequiredScopes.Contains(Name(node!)))
            .ToDictionary(node => Name(node!), node => node!);
        if (desiredScopes.Count != RequiredScopes.Length) throw new InvalidOperationException("Incomplete checked-in scope template.");
        var existing = (await Get("client-scopes", ct)).AsArray().ToDictionary(node => Name(node!), node => node!);
        var clients = (await Get("clients", ct)).AsArray();
        var targetClients = new List<JsonNode>();
        var missingMappers = new List<(string ScopeId, JsonNode Mapper)>();
        var currentLinks = new Dictionary<string, HashSet<string>>();

        // Complete the read-only preflight for every target before making the first write.
        foreach (var name in RequiredScopes)
        {
            var desired = desiredScopes[name];
            if (!existing.TryGetValue(name, out var scope)) continue;
            if (scope["protocol"]?.GetValue<string>() != "openid-connect") Conflict(name);
            foreach (var attribute in desired["attributes"]!.AsObject())
                if (!JsonNode.DeepEquals(scope["attributes"]?[attribute.Key], attribute.Value)) Conflict(name);
            var mappers = (await Get($"client-scopes/{Id(scope)}/protocol-mappers/models", ct)).AsArray();
            foreach (var mapper in desired["protocolMappers"]!.AsArray())
            {
                var matches = mappers.Where(item => Name(item!) == Name(mapper!)).ToArray();
                if (matches.Length > 1) Conflict(name);
                if (matches.Length == 0) { missingMappers.Add((Id(scope), mapper!)); continue; }
                var current = matches[0]!;
                if (current["protocolMapper"]?.GetValue<string>() != mapper!["protocolMapper"]!.GetValue<string>() ||
                    current["protocol"]?.GetValue<string>() != "openid-connect" ||
                    current["consentRequired"]?.GetValue<bool>() != mapper["consentRequired"]!.GetValue<bool>()) Conflict(name);
                foreach (var pair in mapper["config"]!.AsObject())
                    if (!JsonNode.DeepEquals(current["config"]?[pair.Key], pair.Value)) Conflict(name);
            }
        }
        foreach (var app in Apps)
        foreach (var surface in new[] { "mobile", "web" })
        {
            var clientName = $"merchora-{app}-{surface}";
            var client = clients.SingleOrDefault(node => node!["clientId"]!.GetValue<string>() == clientName)
                ?? throw new InvalidOperationException($"Missing expected client: {clientName}.");
            if (client["enabled"]?.GetValue<bool>() != false)
                throw new InvalidOperationException($"Refusing to upgrade enabled client: {clientName}.");
            if (client["protocol"]?.GetValue<string>() != "openid-connect")
                throw new InvalidOperationException($"Conflicting client protocol: {clientName}.");
            var optional = (await Get($"clients/{Id(client)}/optional-client-scopes", ct)).AsArray();
            if (optional.Any(scope => RequiredScopes.Contains(Name(scope!))))
                throw new InvalidOperationException($"Required scope is configured as optional on {clientName}; review manually before promotion.");
            targetClients.Add(client);
            currentLinks[Id(client)] = (await Get($"clients/{Id(client)}/default-client-scopes", ct)).AsArray()
                .Select(node => Name(node!)).ToHashSet(StringComparer.Ordinal);
        }

        var result = new UpgradeResult(RequiredScopes.Count(name => !existing.ContainsKey(name)), missingMappers.Count,
            targetClients.Sum(client => RequiredScopes.Count(name => !currentLinks[Id(client)].Contains(name))));
        if (!apply) return result;
        foreach (var name in RequiredScopes.Where(name => !existing.ContainsKey(name)))
        {
            await Send(HttpMethod.Post, "client-scopes", desiredScopes[name], HttpStatusCode.Created, ct);
        }
        foreach (var (scopeId, mapper) in missingMappers)
            await Send(HttpMethod.Post, $"client-scopes/{scopeId}/protocol-mappers/models", mapper, HttpStatusCode.Created, ct);

        var resolved = (await Get("client-scopes", ct)).AsArray().ToDictionary(node => Name(node!), node => Id(node!));
        foreach (var client in targetClients)
        foreach (var name in RequiredScopes.Where(name => !currentLinks[Id(client)].Contains(name)))
            await Send(HttpMethod.Put, $"clients/{Id(client)}/default-client-scopes/{resolved[name]}", null, HttpStatusCode.NoContent, ct);

        // Re-run the full preflight to verify convergence without issuing additional writes.
        if ((await RunAsync(apply: false, ct)).Changes != 0)
            throw new InvalidOperationException("Scope upgrade did not converge; review local configuration and rerun safely.");
        return result;
    }

    private async Task<JsonNode> Get(string path, CancellationToken ct)
    {
        using var response = await admin.GetAsync($"{Base}/{path}", ct);
        Check(response, HttpStatusCode.OK);
        return JsonNode.Parse(await response.Content.ReadAsStringAsync(ct)) ?? throw new InvalidOperationException("Expected Keycloak JSON.");
    }
    private async Task Send(HttpMethod method, string path, JsonNode? value, HttpStatusCode status, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(method, $"{Base}/{path}");
        if (value != null) request.Content = JsonContent.Create(value);
        using var response = await admin.SendAsync(request, ct);
        Check(response, status);
    }
    private static string Name(JsonNode node) => node["name"]!.GetValue<string>();
    private static string Id(JsonNode node) => Uri.EscapeDataString(node["id"]!.GetValue<string>());
    private static void Check(HttpResponseMessage response, HttpStatusCode expected)
    {
        if (response.StatusCode != expected)
            throw new InvalidOperationException($"Keycloak scope operation expected {(int)expected}, received {(int)response.StatusCode}; no existing settings were overwritten.");
    }
    private static void Conflict(string scope) => throw new InvalidOperationException($"Conflicting existing mapper or scope settings in {scope}; no conflicting settings were overwritten. Review manually.");
}
