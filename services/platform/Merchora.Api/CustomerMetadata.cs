using System.Text.Json;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Tokens;

namespace Merchora.Api;

internal sealed class CustomerMetadata(string issuer,IHttpClientFactory clients) : IDocumentRetriever,IHealthCheck
{
    private readonly string discovery=issuer+"/.well-known/openid-configuration";
    private readonly string keys=issuer+"/protocol/openid-connect/certs";

    public async Task<string> GetDocumentAsync(string address,CancellationToken cancel)
    {
        if(address!=discovery && address!=keys)throw new InvalidOperationException("Unexpected identity document.");
        using var http=clients.CreateClient("customer-metadata");
        using var response=await http.GetAsync(address,cancel);
        if(response.StatusCode!=System.Net.HttpStatusCode.OK)throw new HttpRequestException("Identity metadata unavailable.");
        var body=await response.Content.ReadAsStringAsync(cancel);
        using var doc=JsonDocument.Parse(body);
        if(address==discovery)
        {
            if(doc.RootElement.GetProperty("issuer").GetString()!=issuer ||
                doc.RootElement.GetProperty("jwks_uri").GetString()!=keys)
                throw new InvalidOperationException("Customer metadata mismatch.");
        }
        else if(!new JsonWebKeySet(body).GetSigningKeys().Any(k=>k.KeySize>=2048 && k is RsaSecurityKey or X509SecurityKey))
            throw new InvalidOperationException("Missing Customer signing keys.");
        return body;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context,CancellationToken cancellationToken=default)
    {
        try
        {
            await GetDocumentAsync(discovery,cancellationToken);
            await GetDocumentAsync(keys,cancellationToken);
            return HealthCheckResult.Healthy();
        }
        catch(Exception){return HealthCheckResult.Unhealthy();}
    }
}
