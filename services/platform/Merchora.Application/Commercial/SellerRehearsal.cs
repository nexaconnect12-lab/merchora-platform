namespace Merchora.Application.Rehearsal;

// Fixture composition only. Resolve the current grant, approved listing and net stock from Seller.
public sealed class SellerRehearsal(StoreScope scope,BillingSandbox billing,CommercialSandbox sandbox,
    IMerchandising products,IPrivateCatalog catalog)
{
    private bool Enabled=>billing.Access(scope.Tenant)?.Plan?.Marketplace==true;

    public async Task<CommandReceipt?> StageAsync(IdentityKey actor,Guid draft,string channel,string binding,
        Guid operation,CancellationToken ct)
    {
        if(!Enabled)return null;
        var view=await products.Workspace(actor,scope.Tenant,scope.Store,draft,ct);
        if(view?.Conversion.Product is not {Archived:false} product || view.Listings is not {CanApprove:true} panel ||
            panel.Channels.SingleOrDefault(c=>c.Channel==channel) is not {} listing || !Enabled)return null;
        return sandbox.Stage(scope,operation,product.Id,listing,binding);
    }

    public async Task<CommandReceipt?> SyncAsync(IdentityKey actor,Guid product,int version,Guid operation,CancellationToken ct)
    {
        if(!Enabled)return null;
        var shop=await catalog.PreviewShop(actor,scope.Tenant,scope.Store,new(1,Product:product),ct);
        if(shop?.Items.SingleOrDefault(i=>i.Id==product) is not {} item)return null;
        var view=await products.Workspace(actor,scope.Tenant,scope.Store,item.DraftId,ct);
        if(view?.Listings is not {CanApprove:true} panel || view.Conversion.Product?.Id!=product || !Enabled)return null;
        foreach(var channel in panel.Channels)
        {
            if(sandbox.Draft(scope,channel.Channel,product) is {} staged &&
                (channel.Stale || channel.Blocker!=null || channel.Status!="Approved privately" ||
                 staged.Revision!=channel.Revision))return null;
        }
        return sandbox.Synchronize(scope,operation,item,version);
    }
}
