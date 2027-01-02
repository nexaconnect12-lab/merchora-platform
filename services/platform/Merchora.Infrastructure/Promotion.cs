using Merchora.Application;
using Microsoft.EntityFrameworkCore;

namespace Merchora.Infrastructure;

public sealed partial class Studio
{
    public async Task<SourceResult> Promote(IdentityKey actor,Guid tenant,Guid store,Guid draft,PromotionCommand input,CancellationToken ct)
    {
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        var revision=await LockSourcing(actor,tenant,store,draft,ct);
        if(revision==null)return SourceResult.Missing;
        var member=await Editors(actor,tenant,store).SingleAsync(ct);
        var row=await Options(tenant,store,draft).AsTracking().SingleOrDefaultAsync(v=>v.Id==input.Id,ct);
        if(row==null)return SourceResult.Missing;
        if(!input.Valid() || row.Archived || revision!=input.DraftRevision || row.Revision!=input.VariantRevision ||
            row.Stock is not {} stock || stock.Revision!=input.ExpectedRevision || stock.VariantRevision!=row.Revision)
            return SourceResult.Conflict;

        if(!member.CanApproveProducts)return SourceResult.Missing;
        var now=InventoryNow();
        Promotion? campaign=null;
        if(input.Stop)
        {
            if(stock.Campaign==null)return SourceResult.Conflict;
        }
        else
        {
            var workspace=await LoadWorkspace(actor,tenant,store,draft,ct);
            var listing=workspace?.Listings?.Channels.SingleOrDefault(l=>l.Channel=="store");
            if(listing is not {Status:"Approved privately",Stale:false,Blocker:null,Preview.Mode:"ready-stock"} ||
                listing.Revision!=input.ListingRevision || stock.Pin==null || stock.Pin!=workspace!.Verification ||
                listing.Preview.Options.Any(o=>o.Currency!="THB"))return SourceResult.Conflict;
            campaign=new(Guid.NewGuid(),listing.Revision,input.Percent,input.Coupon,now,now.AddHours(input.Hours));
        }
        row.Stock=stock with {
            Campaign=campaign,Revision=stock.Revision+1,CountRevision=stock.CountRevision??stock.Revision,
            Movements=[..stock.Movements,new(stock.Revision+1,now,member.UserProfileId,row.Sku,null,
                input.Stop?"end promotion":"start promotion",0,stock.Quantity,stock.Quantity,0,
                Note:campaign==null?"Campaign ended":$"{input.Percent}% {input.Coupon} until {campaign.Ends:O}")]
        };
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return SourceResult.Saved;
    }
}
