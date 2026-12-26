namespace Merchora.Infrastructure;

internal sealed class CommercialEvent
{
    public Guid Tenant {get;init;}
    public int Sequence {get;init;}
    public Guid Operation {get;init;}
    public Guid Actor {get;init;}
    public Guid? Store {get;init;}
    public DateTimeOffset At {get;init;}
    public required string Kind {get;init;}
    public required string Payload {get;init;}
}
