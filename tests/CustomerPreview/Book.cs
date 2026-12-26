using System.Text.Json;
using System.Text.Json.Serialization;

record Option(string Id,string Label,int Cents,int? Stock);
record Product(string Store,string Title,Option[] Options);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
record Pick(string Id,int Cents,int Quantity);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
record Request(Guid Id,string Address,Pick[] Lines);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
record Change(Guid Id,int Revision,string Action);
record Item(string Id,string Title,string Label,int Quantity,int Cents);
record Notice(Guid OrderId,string Status,int Revision,DateTimeOffset Updated,bool Seen=false);
record Order(Guid Id,string Store,string Address,Item[] Items,int Total,string Status,int Revision,DateTimeOffset Updated);

// Disposable, single-process fixture. No Seller inventory, real orders or payment.
sealed class Book(string catalog)
{
    readonly Dictionary<string,(Product Product,Option Variant)> options=JsonSerializer
        .Deserialize<Product[]>(catalog,JsonSerializerOptions.Web)!
        .SelectMany(p=>p.Options.Select(v=>(p,v))).ToDictionary(pair=>pair.v.Id);
    readonly Dictionary<(string Actor,Guid Id),(string Payload,Order Receipt)> orders=[];
    readonly Dictionary<string,List<Notice>> inbox=[];
    void Notify(string actor,Order r)
    {
        if(!inbox.TryGetValue(actor,out var entries))inbox[actor]=entries=[];
        entries.Insert(0,new(r.Id,r.Status,r.Revision,r.Updated));
    }
    readonly object gate=new();

    IResult Snapshot(string actor)=>Results.Ok(new {notices=inbox.GetValueOrDefault(actor,[]).ToArray(),orders=orders.Where(e=>e.Key.Actor==actor)
        .Select(e=>e.Value.Receipt).OrderByDescending(r=>r.Updated).ToArray()});

    public IResult List(string actor){lock(gate)return Snapshot(actor);}

    public IResult Place(string actor,Request request)
    {
        if(request.Id==Guid.Empty || request.Address is not ("Demo home" or "Demo office") ||
            request.Lines is not {Length:>0 and <=10} || request.Lines.Any(l=>l==null ||
            l.Id==null || !options.ContainsKey(l.Id) || l.Quantity is <1 or >10) ||
            request.Lines.DistinctBy(l=>l.Id).Count()!=request.Lines.Length) return Results.BadRequest();
        var key=(actor,request.Id);
        var payload=JsonSerializer.Serialize(request);
        lock(gate)
        {
            if(orders.TryGetValue(key,out var prior))
                return prior.Payload==payload?Snapshot(actor):Results.Conflict();
            if(orders.Count>=200 || orders.Keys.Count(k=>k.Actor==actor)>=40) return Results.Conflict();
            var first=options[request.Lines[0].Id];
            var items=new List<Item>();
            foreach(var line in request.Lines)
            {
                var (product,v)=options[line.Id];
                if(product.Store!=first.Product.Store || (v.Stock==null)!=(first.Variant.Stock==null)
                    || v.Cents!=line.Cents) return Results.Conflict();
                var used=orders.Values.Where(o=>o.Receipt.Status!="Cancelled")
                    .SelectMany(o=>o.Receipt.Items).Where(i=>i.Id==line.Id).Sum(i=>i.Quantity);
                if(v.Stock is int stock && used+line.Quantity>stock) return Results.Conflict();
                items.Add(new(v.Id,product.Title,v.Label,line.Quantity,v.Cents));
            }
            orders.Add(key,(payload,new(request.Id,first.Product.Store,request.Address,items.ToArray(),
                items.Sum(i=>i.Quantity*i.Cents),first.Variant.Stock==null?"Requested":"Reserved",1,DateTimeOffset.UtcNow)));
            Notify(actor,orders[key].Receipt);
            return Snapshot(actor);
        }
    }

    public IResult Move(string actor,Change change)
    {
        lock(gate)
        {
            var key=(actor,change.Id);
            if(!orders.TryGetValue(key,out var saved)) return Results.NotFound();
            var r=saved.Receipt;
            if(r.Revision!=change.Revision)return Results.Conflict();
            if(change.Action=="read")
            {
                var list=inbox[actor];
                for(int i=0;i<list.Count;i++)
                    if(list[i].OrderId==change.Id && list[i].Revision<=r.Revision)list[i]=list[i] with {Seen=true};
                return Snapshot(actor);
            }
            var next=(r.Status,change.Action) switch
            {
                ("Requested","simulate-quote")=>"Quoted",
                ("Quoted","accept")=>"Reserved",
                ("Requested" or "Quoted" or "Reserved","cancel")=>"Cancelled",
                ("Reserved","simulate-ship")=>"Shipped",
                ("Shipped","simulate-delivery")=>"Delivered",
                _=>null
            };
            if(next==null)return Results.Conflict();
            orders[key]=(saved.Payload,r with {Status=next,Revision=r.Revision+1,Updated=DateTimeOffset.UtcNow});
            Notify(actor,orders[key].Receipt);
            return Snapshot(actor);
        }
    }
}
