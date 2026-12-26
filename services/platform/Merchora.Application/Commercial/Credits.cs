using Merchora.Application;

namespace Merchora.Application.Rehearsal;

public sealed record CreditEntry(Guid Request,Guid Invoice,int Units,string Status,AiUsage? Usage);

public sealed partial class BillingSandbox : ISubscriptionEntitlements
{
    private readonly Dictionary<Guid,CreditEntry> ledger=[];

    public int Available(Guid current)
    {
        lock(gate)
        {
            if(Access(current)?.Plan is not {} plan)return 0;
            return plan.Credits-ledger.Values.Where(e=>e.Invoice==active!.Operation && e.Status!="Released").Sum(e=>e.Units);
        }
    }

    public Task<bool> CanProcessAsync(Guid tenantId,CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(Available(tenantId)>0);
    }

    public CreditEntry? Hold(Guid current,Guid invoice,Guid request,int units)
    {
        if(current!=tenant || request==Guid.Empty || units<=0)return null;
        lock(gate)
        {
            if(ledger.TryGetValue(request,out var old))
                return old.Invoice==invoice && old.Units==units?old:null;
            if(active?.Operation!=invoice || ledger.Count>=10000 || units>Available(current))return null;
            return ledger[request]=new(request,invoice,units,"Held",null);
        }
    }

    // Completion always belongs to the original term, even after renewal.
    public CreditEntry? Finish(Guid current,Guid request,AiUsage usage)
    {
        if(current!=tenant || usage is not {Provider:"mock",Model:"deterministic-v1",EstimatedCost:0,Attempts:1} ||
            usage.Duration<TimeSpan.Zero || usage.Error is not (null or "failed" or "cancelled") ||
            !Merchora.Domain.StoreConfigurationInput.Currencies.Split(' ').Contains(usage.Currency))return null;
        lock(gate)
        {
            if(!ledger.TryGetValue(request,out var old))return null;
            if(old.Status!="Held")return old.Usage==usage?old:null;
            return ledger[request]=old with {Status=usage.Error==null?"Consumed":"Released",Usage=usage};
        }
    }

    public CreditEntry[] Usage(Guid current)
    {
        lock(gate)return current==tenant?ledger.Values.ToArray():[];
    }
}
