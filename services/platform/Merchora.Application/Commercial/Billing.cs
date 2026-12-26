using Merchora.Application;

namespace Merchora.Application.Rehearsal;

public sealed record TestPlan(string Tier,string Currency,decimal Price,int Stores,int Credits,bool Marketplace,bool Premium);
public sealed record TestInvoice(Guid Operation,int Revision,TestPlan Plan,DateOnly Start,DateOnly End,string Status);

// One tenant-wide instance per fixture, shared by all of that tenant's stores.
public sealed partial class BillingSandbox
{
    private readonly Guid tenant;
    private readonly TimeProvider clock;
    private readonly object gate=new();
    private readonly List<TestInvoice> invoices=[];
    private readonly Dictionary<Guid,(int Expected,TestPlan Plan,bool Paid,TestInvoice Invoice)> receipts=[];
    private readonly Dictionary<Guid,int> cancellations=[];
    private TestInvoice? active;
    private bool cancelled;
    private int revision;
    private DateOnly Today=>DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);

    public BillingSandbox(Guid tenant,TimeProvider clock)
    {
        if(tenant==Guid.Empty)throw new ArgumentException("Missing tenant.");
        this.tenant=tenant;
        this.clock=clock;
    }

    public TestInvoice? Bill(Guid current,Guid operation,int expected,TestPlan plan,bool mockPaid)
    {
        if(current!=tenant || operation==Guid.Empty || plan.Tier is not ("trial" or "professional" or "business" or "studio") ||
            plan.Stores is <0 or >1000 || plan.Credits is <0 or >1000000 || plan.Price is <0 or >1000000 ||
            plan.Tier=="trial" && plan.Price!=0 || !Merchora.Domain.StoreConfigurationInput.Currencies.Split(' ').Contains(plan.Currency) ||
            decimal.Round(plan.Price,Pricing.Digits(plan.Currency))!=plan.Price)return null;
        lock(gate)
        {
            if(receipts.TryGetValue(operation,out var prior))
                return (expected,plan,mockPaid)==(prior.Expected,prior.Plan,prior.Paid)?prior.Invoice:null;
            var start=Today;
            if(expected!=revision || cancellations.ContainsKey(operation) || revision>=10000 ||
                active!=null && start<active.End || plan.Tier=="trial" && invoices.Count>0)return null;
            var paid=plan.Price==0 || mockPaid;
            var invoice=new TestInvoice(operation,++revision,plan,start,start.AddMonths(1),paid?"Paid (mock)":"Declined");
            invoices.Add(invoice);
            receipts.Add(operation,(expected,plan,mockPaid,invoice));
            if(paid){active=invoice;cancelled=false;}
            return invoice;
        }
    }

    public bool CancelRenewal(Guid current,Guid operation,int expected)
    {
        lock(gate)
        {
            if(current!=tenant || operation==Guid.Empty || receipts.ContainsKey(operation))return false;
            if(cancellations.TryGetValue(operation,out var prior))return expected==prior;
            if(revision!=expected || cancelled || active==null || Today>=active.End)return false;
            cancellations.Add(operation,expected);
            cancelled=true;
            revision++;
            return true;
        }
    }

    public TestInvoice[] Invoices(Guid current)
    {
        lock(gate)return current==tenant?invoices.ToArray():[];
    }

    public (int Revision,bool Cancelled,TestPlan? Plan)? Access(Guid current)
    {
        lock(gate)
        {
            if(current!=tenant)return null;
            var now=Today;
            return (revision,cancelled,active!=null && now>=active.Start && now<active.End?active.Plan:null);
        }
    }

    public bool CanAddStore(Guid current,int existing)=>existing>=0 && Access(current)?.Plan?.Stores>existing;
}
