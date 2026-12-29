using System.Security.Cryptography;
using System.Text.Json;
using Merchora.Application;

namespace Merchora.Infrastructure;

// The host supplies the private store and its sponsor. No HTTP request may select either.
public sealed record CustomerStore(Guid Tenant,Guid Store,IdentityKey Sponsor)
{
    internal Guid Owner(IdentityKey customer)
    {
        if(Tenant==Guid.Empty||Store==Guid.Empty||string.IsNullOrWhiteSpace(customer.Issuer)||
           string.IsNullOrWhiteSpace(customer.Subject)||customer.Issuer==Sponsor.Issuer)
            throw new ArgumentException("A distinct scoped customer identity is required.");
        var input=JsonSerializer.SerializeToUtf8Bytes(new[]{"customer-order-v1",Tenant.ToString("N"),
            Store.ToString("N"),customer.Issuer,customer.Subject});
        var bytes=SHA256.HashData(input);
        // UUIDv8 domain, distinct from the randomly generated Seller profile and legacy fixture IDs.
        bytes[6]=(byte)((bytes[6]&15)|128);
        bytes[8]=(byte)((bytes[8]&63)|128);
        return new Guid(bytes.AsSpan(0,16),bigEndian:true);
    }

    public Task<OrderDesk?> History(Studio studio,IdentityKey customer,CancellationToken ct)=>
        studio.DeskCore(Sponsor,Tenant,Store,Owner(customer),ct);

    public Task<SourceResult> Submit(Studio studio,IdentityKey customer,PreviewRequest request,CancellationToken ct)=>
        studio.RequestCore(Sponsor,Tenant,Store,request,Owner(customer),ct);

    public Task<SourceResult> Change(Studio studio,IdentityKey customer,OrderDecision decision,CancellationToken ct)=>
        decision.Action is "accept" or "cancel" or "return"
            ?studio.DecideCore(Sponsor,Tenant,Store,decision,Owner(customer),ct)
            :Task.FromResult(SourceResult.Missing);
}
