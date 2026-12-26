using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using System.Net;
using System.Net.Http.Json;
using Merchora.Application;
using Merchora.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Merchora.Tests.Live;

[Trait("Category","Live")]
public sealed class CommercialPersistenceTests(LiveStack stack):IClassFixture<LiveStack>
{
    [LiveFact]
    public async Task CommercialJournalSurvivesHostRestartAndConcurrentRequests()
    {
        var owner=await stack.Token();
        var stranger=await stack.Token(username:"stranger");
        await using var setup=stack.NewDb();
        var connection=setup.Database.GetConnectionString()!;
        var grant=await StoreTestData.Seed(setup,new IdentityKey(stack.Issuer,stack.MemberSubject));
        var path="/api/commerce/simulation/"+grant.TenantId;
        Task<OwnedHost> Start()=>OwnedHost.Start(LiveStack.Required("MERCHORA_LIVE_API_DLL"),new(){
            ["ConnectionStrings__Platform"]=connection,["Identity__Authority"]=stack.Issuer,
            ["Commerce__Mode"]="PrivateSimulation"
        });
        async Task<HttpResponseMessage> Send(OwnedHost host,string route,string token,object? body=null)
        {
            using var message=new HttpRequestMessage(body==null?HttpMethod.Get:HttpMethod.Post,host.Address+path+route);
            message.Headers.Authorization=new("Bearer",token);
            if(body!=null)message.Content=JsonContent.Create(body,body.GetType());
            return await stack.Http.SendAsync(message);
        }
        var trial=new {operation=Guid.NewGuid(),confirmed=true,input=0};
        string original;
        await using(var host=await Start())
        {
            using var denied=await Send(host,"/trial",stranger,trial);
            Assert.Equal(HttpStatusCode.NotFound,denied.StatusCode);
            using var first=await Send(host,"/trial",owner,trial);
            Assert.Equal(HttpStatusCode.OK,first.StatusCode);
            original=await first.Content.ReadAsStringAsync();
            var attempts=await Task.WhenAll(Enumerable.Range(0,12).Select(async _=>{
                using var response=await Send(host,"/hold",owner,new {operation=Guid.NewGuid(),confirmed=true,input=trial.operation});
                return response.StatusCode;
            }));
            Assert.Equal(10,attempts.Count(c=>c==HttpStatusCode.OK));
            Assert.Equal(2,attempts.Count(c=>c==HttpStatusCode.NotFound));
        }
        await using(var host=await Start())
        {
            using var replay=await Send(host,"/trial",owner,trial);
            Assert.Equal(HttpStatusCode.OK,replay.StatusCode);
            Assert.Equal(original,await replay.Content.ReadAsStringAsync());
            using var after=await Send(host,"/billing",owner);
            var view=await after.Content.ReadFromJsonAsync<BillingView>();
            Assert.Equal(0,view!.Available);
            Assert.Equal(10,view.Usage.Length);
            Assert.Single(view.Invoices);
            using var store=await Send(host,"/stores/"+grant.StoreId+"/history",owner);
            Assert.Equal(HttpStatusCode.OK,store.StatusCode);
            // This schema belongs exclusively to the test. A downgrade must leave the populated journal intact.
            await using(var isolated=stack.NewDb())
            {
                var migrations=isolated.Database.GetMigrations().ToArray();
                var index=Array.FindIndex(migrations,m=>m.EndsWith("_CommercialEvents",StringComparison.Ordinal));
                Assert.True(index>0);
                var error=await Assert.ThrowsAsync<PostgresException>(()=>
                    isolated.GetService<IMigrator>().MigrateAsync(migrations[index-1]));
                Assert.Equal("P0001",error.SqlState);
            }
            using var preserved=await Send(host,"/trial",owner,trial);
            Assert.Equal(original,await preserved.Content.ReadAsStringAsync());
            setup.Remove(await setup.TenantMembers.SingleAsync(m=>m.TenantId==grant.TenantId));
            await setup.SaveChangesAsync();
            using var revoked=await Send(host,"/trial",owner,trial);
            Assert.Equal(HttpStatusCode.NotFound,revoked.StatusCode);
        }
    }
}
