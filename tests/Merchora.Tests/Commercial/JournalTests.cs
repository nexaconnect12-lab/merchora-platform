using Merchora.Application;
using Merchora.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Merchora.Tests;

public sealed partial class CommercialTests
{
    [Fact]
    public async Task CommercialSchemaDriftRemovesReadiness()
    {
        await using var factory=new ApiFactory();
        using var client=factory.CreateClient();
        using var scope=factory.Services.CreateScope();
        var db=scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        Assert.Equal(System.Net.HttpStatusCode.OK,(await client.GetAsync("/health/ready")).StatusCode);
        await db.Database.ExecuteSqlRawAsync("ALTER TABLE \"CommercialEvents\" RENAME COLUMN \"Payload\" TO \"Unavailable\"");
        Assert.Equal(System.Net.HttpStatusCode.ServiceUnavailable,(await client.GetAsync("/health/ready")).StatusCode);
        Assert.Equal(System.Net.HttpStatusCode.OK,(await client.GetAsync("/health/live")).StatusCode);
    }

    [Fact]
    public async Task JournalReopensWithOriginalReceiptsAndChecksCurrentOwner()
    {
        await using var f=new ApiFactory{SeedStore=true};
        using var client=f.CreateClient();
        var actor=new IdentityKey("test-issuer","member");
        var tenant=ApiFactory.Tenant;
        var op=Guid.NewGuid();
        var hold=Guid.NewGuid();
        var clock=new Clock();
        CommercialReceipt? receipt;
        using(var scope=f.Services.CreateScope())
        {
            var journal=new CommercialJournal(scope.ServiceProvider.GetRequiredService<PlatformDbContext>(),clock);
            receipt=await journal.Bill(actor,tenant,op,new(0,Plan,true));
            Assert.NotNull(receipt);
            Assert.NotNull(await journal.Hold(actor,tenant,hold,new(op,6)));
            Assert.Null(await journal.Hold(actor,tenant,Guid.NewGuid(),new(op,5)));
            Assert.Null(await journal.Billing(actor,Guid.NewGuid()));
            Assert.Null(await journal.Billing(new("different","member"),tenant));
        }
        using(var scope=f.Services.CreateScope())
        {
            var db=scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
            var journal=new CommercialJournal(db,clock);
            Assert.Equal(receipt,await journal.Bill(actor,tenant,op,new(0,Plan,true)));
            Assert.Null(await journal.Bill(actor,tenant,op,new(0,Plan,false)));
            Assert.Equal(4,(await journal.Billing(actor,tenant))!.Available);
            var usage=new CreditCompletion(hold,new("mock","deterministic-v1",TimeSpan.Zero,0,"SGD",null,1,null));
            Assert.Equal(3,(await journal.Finish(actor,tenant,Guid.NewGuid(),usage))!.Sequence);
            Assert.Null(await journal.Finish(actor,tenant,Guid.NewGuid(),usage));
            Assert.NotNull(await journal.Cancel(actor,tenant,Guid.NewGuid(),1));
            clock.Now=clock.Now.AddMonths(1);
            var expired=await journal.Billing(actor,tenant);
            Assert.Equal(0,expired!.Available);
            Assert.Equal("Consumed",Assert.Single(expired.Usage).Status);
            Assert.True(expired.Cancelled);
            db.Remove(await db.TenantMembers.SingleAsync());
            await db.SaveChangesAsync();
            Assert.Null(await journal.Bill(actor,tenant,op,new(0,Plan,true)));
            Assert.Null(await journal.Billing(actor,tenant));
        }
    }
}
