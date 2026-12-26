using Merchora.Domain;

namespace Merchora.Application.Rehearsal;

// Construct only from trusted, freshly authorized snapshots in the isolated host.
// Keys are scoped to one instance. This type has no network or DI registration.
public readonly record struct StoreScope(Guid Tenant,Guid Store);
public sealed record ChannelDraft(string Channel,Guid Product,int Revision,string Title,string Description,
    int Photo,string Mode,IReadOnlyList<ListingOption> Options);
public sealed record CommandReceipt(Guid Operation,int Sequence,string Action,Guid Resource);

public sealed partial class CommercialSandbox
{
    private readonly StoreScope scope;
    private readonly object gate=new();
    private readonly Dictionary<Guid,(string Input,CommandReceipt Receipt)> journal=[];
    private readonly Dictionary<(string,Guid),ChannelDraft> drafts=[];

    public CommercialSandbox(StoreScope scope)
    {
        if(scope.Tenant==Guid.Empty || scope.Store==Guid.Empty)throw new ArgumentException("Missing scope.");
        this.scope=scope;
    }

    // A command validates and calculates before committing its state change.
    private CommandReceipt? Apply(StoreScope current,Guid operation,string action,Guid resource,object payload,Func<bool> commit)
    {
        if(current!=scope || operation==Guid.Empty || resource==Guid.Empty)return null;
        var input=System.Text.Json.JsonSerializer.Serialize(new {action,resource,payload});
        lock(gate)
        {
            if(journal.TryGetValue(operation,out var prior))return prior.Input==input?prior.Receipt:null;
            if(journal.Count>=10000 || !commit())return null;
            var result=new CommandReceipt(operation,journal.Count+1,action,resource);
            journal.Add(operation,(input,result));
            return result;
        }
    }

    public CommandReceipt[] History(StoreScope current)
    {
        lock(gate)return current==scope?journal.Values.Select(v=>v.Receipt).OrderBy(v=>v.Sequence).ToArray():[];
    }

    public ChannelDraft? Draft(StoreScope current,string channel,Guid product)
    {
        lock(gate)return current==scope?drafts.GetValueOrDefault((channel,product)):null;
    }

    public CommandReceipt? Stage(StoreScope current,Guid operation,Guid product,ListingView listing,string expectedBinding)
    {
        if(listing is not {Channel:"shopee" or "lazada" or "tiktok",Status:"Approved privately",Stale:false,
            Blocker:null,Revision:>0,Binding.Length:64,Preview.Photo:>0,Preview.Options.Length:>0} ||
            listing.Binding!=expectedBinding)return null;
        var p=listing.Preview;
        var options=p.Options.ToArray();
        if(string.IsNullOrWhiteSpace(p.Title) || options.Any(o=>o==null || !ValidPrice(o.Currency,o.Price)))return null;
        var draft=new ChannelDraft(listing.Channel,product,listing.Revision,p.Title,p.Description,p.Photo,p.Mode,Array.AsReadOnly(options));
        return Apply(current,operation,"stage",product,new {draft,expectedBinding},()=>{
            var key=(listing.Channel,product);
            if(drafts.TryGetValue(key,out var old) && old.Revision>=listing.Revision)return false;
            drafts[key]=draft;
            return true;
        });
    }

    private static bool ValidPrice(string currency,string price)=>
        StoreConfigurationInput.Currencies.Split(' ').Contains(currency) && Pricing.Parse(price,Pricing.Digits(currency))>0;
}
