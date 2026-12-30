using System.Security.Cryptography;
using System.Text.Json;
using Merchora.Application;
using Microsoft.EntityFrameworkCore;

namespace Merchora.Infrastructure;

public sealed partial class Studio
{
    private async Task<ListingPanel?> ListingOptions(IdentityKey actor,Guid tenant,Guid store,Guid draft,
        int revision,ConversionView conversion,AvailabilityView? source,VariantInfo[] variants,CancellationToken ct)
    {
        if(conversion.Product is not {} product) return null;
        var listings=await Masters(tenant,store).AsNoTracking().Where(p=>p.DraftId==draft).Select(p=>p.Listings).SingleAsync(ct);
        var canApprove=await Editors(actor,tenant,store).AnyAsync(m=>m.CanApproveProducts,ct);
        var active=variants.Where(v=>!v.Archived).ToArray();
        var check=source?.Configuration;
        ListingView Channel(string channel)
        {
            var prior=listings?.SingleOrDefault(l=>l.Channel==channel);
            var prices=active.Select(v=>v.Quotes.SingleOrDefault(q=>q.Channel==channel && v.PriceCurrent &&
                q.PriceRevision==v.Price!.Revision)).ToArray();
            // The private storefront checks live availability on every offer and checkout.
            // Keep the old wire shape for marketplace channels and pre-upgrade approvals.
            string Binding(bool includeStock)=>Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new {
                tenant,store,draft,DraftRevision=revision,product.Id,ProductRevision=product.Revision,conversion.VariantRevision,conversion.ApprovedPhoto,
                channel,source?.SourceRevision,Shop=source?.Shop.Id,ShopRevision=source?.Shop.Revision,check,
                Items=active.Select((v,index)=>includeStock ? (object)new {v.Id,v.Revision,
                    VerifiedQuantity=v.VerifiedQuantity>0 || (channel=="store" && v.Stock is {Dispatched:>0} shipped &&
                        shipped.VariantRevision==v.Revision && shipped.Pin!=null && shipped.Pin==Verification(source))
                        ? v.VerifiedQuantity+(v.Stock?.Dispatched??0) : 0,
                    Stock=v.Stock?.CountRevision??v.Stock?.Revision,
                    Price=v.Price?.Revision,Quote=prices[index]?.Revision} :
                    new {v.Id,v.Revision,Price=v.Price?.Revision,Quote=prices[index]?.Revision})
            })));
            var binding=Binding(channel!="store");
            string? blocker=product.Archived?"Restore the product first.":
                !conversion.Matches(revision)?"Refresh the private product first.":
                product.Snapshot.ApprovedPhoto==0?"Approve a photo and refresh the product.":
                prices.Any(q=>q==null)?"Save a current destination price for every active variant.":
                prices.Select(q=>q!.Currency).Distinct().Count()!=1?"Use one currency for this listing.":
                check is not {CheckCurrent:true,Availability:"available"}?"Recheck availability at the source.":
                check.Mode=="ready-stock" && active.Any(v=>v.VerifiedQuantity<=0)?"Out of stock · verify each variant.":null;
            var preview=new ListingPreview(prior?.Preview.Title??product.Name,
                prior?.Preview.Description??product.Snapshot.Attributes.GetValueOrDefault("description","").Replace("\r",""),
                product.Snapshot.ApprovedPhoto,check?.Mode??"unconfigured",
                active.Select((v,index)=>new ListingOption(v.Size,v.Color,prices[index]?.Currency??"",prices[index]?.Selling??"")).ToArray());
            var stale=prior!=null && prior.Binding!=binding &&
                (channel!="store" || prior.Binding!=Binding(true));
            return new(channel,prior?.Revision??0,stale?"Needs review":prior?.Status??"Not prepared",stale,binding,blocker,preview);
        }
        return new(canApprove,new[]{"store","shopee","lazada","tiktok"}.Select(Channel).ToArray());
    }

    public async Task<SourceResult> ReviewListing(IdentityKey actor,Guid tenant,Guid store,Guid draft,ListingCommand input,CancellationToken ct)
    {
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        var revision=await LockSourcing(actor,tenant,store,draft,ct);
        if(revision==null) return SourceResult.Missing;
        var view=await LoadWorkspace(actor,tenant,store,draft,ct);
        if(view?.Listings is not {} panel || view.Conversion.Product is not {Archived:false} product)
            return SourceResult.Missing;
        if(input.Action is "approve" or "reject" && !panel.CanApprove) return SourceResult.Missing;
        var channel=panel.Channels.SingleOrDefault(c=>c.Channel==input.Channel);
        if(!input.Valid() || revision!=input.DraftRevision || product.Revision!=input.ProductRevision ||
            channel==null || channel.Binding!=input.Binding || channel.Revision!=input.ExpectedRevision)
            return SourceResult.Conflict;
        var status=input.Action switch
        {
            "save" when view.Conversion.Matches(view.DraftRevision) => "Draft",
            "submit" when channel.Status=="Draft" && channel.Blocker==null => "Pending review",
            "approve" when channel.Status=="Pending review" && channel.Blocker==null => "Approved privately",
            "reject" when channel.Status=="Pending review" => "Rejected",
            "archive" when channel.Revision>0 && channel.Status!="Archived" => "Archived",
            _ => null
        };
        if(status==null || input.Action!="save" &&
            (channel.Preview.Title!=input.Title || channel.Preview.Description!=input.Description)) return SourceResult.Conflict;
        var row=await Masters(tenant,store).AsTracking().SingleAsync(p=>p.Id==product.Id,ct);
        var preview=channel.Preview with {Title=input.Title,Description=input.Description};
        row.Listings=[..(row.Listings??[]).Where(l=>l.Channel!=channel.Channel),
            new StoreListing(channel.Channel,channel.Revision+1,status,channel.Binding,preview)];
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return SourceResult.Saved;
    }
}
