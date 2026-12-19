using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Merchora.Api;
using Merchora.Application;
using Merchora.Application.ReviewV2;
using Merchora.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Xunit;

namespace Merchora.Tests.Live;

public sealed partial class ReviewPersistenceDatabaseTests
{
    private readonly ReviewV2PrivateCodec webKey=new(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32),"session");
    private static string WebHandle()=>Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+','-').Replace('/','_');
    private PostgresReviewStore WebStore()=>new(sources[ReviewStorageRole.SecurityWebV2],ReviewStorageRole.SecurityWebV2,OfflineReviewEligibilityTests.G(1),
        new(securityFactory!.Issuer,securityFactory.PublicIssuer,ReviewV2SecuritySettingsProfile().Audience,ReviewV2SecuritySettingsProfile().Client),TimeSpan.FromMinutes(20),clock);
    private Task<ReviewV2WebResult> WebCall(string action,string cookie,JsonObject? extra=null,ReviewV2CallerFacts? caller=null){var b=extra?.DeepClone().AsObject()??new();b["cookie"]=cookie;
        return WebStore().WebCallAsync(action,JsonSerializer.SerializeToElement(b),webKey,caller??SecurityCaller(),"synthetic-private-security-access-token",default);}
    private async Task<(string Cookie,JsonObject Data)> WebSetup(){await SapiSetup(extra:new Dictionary<string,string>{{"ReviewV2:SecurityConfirmationEnabled","true"}});
        Assert.Equal(System.Net.HttpStatusCode.OK,(await SapiPost(await LbiRequest(ReviewerLifecycleAction.BindIdentity))).StatusCode);
        var c=await LbiRequest(ReviewerLifecycleAction.ValidateMfa,addProof:false);var f=JsonNode.Parse(await securityClient.GetStringAsync(SapiPath("/confirmation-context")))!;
        var cookie=WebHandle();Assert.Null((await WebCall("session-create",cookie)).Error);return(cookie,new(){["command"]=SapiBody(c),["confirmation"]=f,["state"]="Prepared"});}
    [ReviewPersistenceDatabaseFact]
    public async Task SwiConfirmationUsesSelectOnlyCurrentPinsAndContainsNoIdentityOrProof(){var(_,data)=await WebSetup();var text=data["confirmation"]!.ToJsonString();
        Assert.Contains("Generated reviewer",text);Assert.DoesNotContain(candidate.Actor.Subject,text);Assert.DoesNotContain(proposer.Actor.Subject,text);Assert.DoesNotContain("Attestation",text);
        for(var n=0;n<3;n++)Assert.Equal(System.Net.HttpStatusCode.OK,(await securityClient.GetAsync(SapiPath("/confirmation-context"))).StatusCode);
        await SetGrant(proposer with{Active=false});await SapiError(await securityClient.GetAsync(SapiPath("/confirmation-context")),403,"access_denied");await LbiCounts(1,1);}
    [ReviewPersistenceDatabaseFact]
    public async Task SwiLoginIsEncryptedBoundedAndConsumedOnceBeforeExchange(){await SapiSetup();var cookie=WebHandle();var secret=WebHandle();
        Assert.Null((await WebCall("login-create",cookie,new(){["data"]=new JsonObject{["verifier"]=secret}})).Error);
        await using(var db=Owner()){var row=await db.Set<ReviewV2SecurityWebRow>().SingleAsync();Assert.DoesNotContain(cookie,row.Ciphertext);Assert.DoesNotContain(secret,row.Ciphertext);}
        var results=await Task.WhenAll(Enumerable.Range(0,2).Select(_=>WebCall("login-take",cookie)));Assert.Single(results,x=>x.Error is null);
        Assert.NotNull((await WebCall("login-take",cookie)).Error);await LbiCounts(0,0);}
    [ReviewPersistenceDatabaseFact]
    public async Task SwiSessionPinsAreIndependentEncryptedAndDenyOnlyRevocableAfterGrantLoss(){var(cookie,_)=await WebSetup();
        Assert.Equal("synthetic-private-security-access-token",await WebStore().WebBearerAsync(cookie,webKey,default));Assert.Null((await WebCall("session-load",cookie)).Error);
        Assert.ThrowsAny<System.Security.Cryptography.CryptographicException>(()=>{using var db=Owner();var row=db.Set<ReviewV2SessionSecretRow>().Single(x=>x.SessionHash==PostgresReviewStore.BrokerHash(cookie));sessionCipher.Open<JsonElement>("security-web/session/"+row.SessionHash,row.Ciphertext);});
        await SetGrant(proposer with{Active=false});Assert.Equal(ReviewPersistenceError.Denied,(await WebCall("session-load",cookie)).Error);
        Assert.Null((await WebCall("session-revoke",cookie)).Error);Assert.Null((await WebCall("session-revoke",cookie)).Error);Assert.Null(await WebStore().WebBearerAsync(cookie,webKey,default));await LbiCounts(1,1);}
    [ReviewPersistenceDatabaseFact]
    public async Task SwiIntentSessionActorPurposeAndProviderCannotBeBorrowed(){var(cookie,data)=await WebSetup();var handle=WebHandle();Assert.Null((await WebCall("intent-create",cookie,new(){["id"]=handle,["data"]=data.DeepClone()})).Error);
        foreach(var caller in new[]{SecurityCaller(peer),SecurityCaller() with{SessionDigest=H("foreign-provider")},SecurityCaller() with{Purpose=ReviewV2Purpose.BusinessReview}})
            Assert.Equal(ReviewPersistenceError.Denied,(await WebCall("intent-get",cookie,new(){["id"]=handle},caller)).Error);
        var other=WebHandle();Assert.Null((await WebCall("session-create",other)).Error);Assert.Equal(ReviewPersistenceError.Denied,(await WebCall("intent-get",other,new(){["id"]=handle})).Error);await LbiCounts(1,1);}
    [ReviewPersistenceDatabaseFact]
    public async Task SwiIntentCompareAndSwapHasOneWinnerAndNeverDispatches(){var(cookie,data)=await WebSetup();var handle=WebHandle();Assert.Null((await WebCall("intent-create",cookie,new(){["id"]=handle,["data"]=data.DeepClone()})).Error);data["state"]="ProofPending";
        var results=await Task.WhenAll(Enumerable.Range(0,2).Select(_=>WebCall("intent-put",cookie,new(){["id"]=handle,["version"]="0",["data"]=data.DeepClone()})));Assert.Single(results,x=>x.Error is null);
        Assert.Equal("1",(await WebCall("intent-get",cookie,new(){["id"]=handle})).Value!.Value.GetProperty("version").GetString());await LbiCounts(1,1);}
    [ReviewPersistenceDatabaseFact]
    public async Task SwiSemanticBindingsCannotRebaseButProofCanBeReplaced(){var(cookie,data)=await WebSetup();var handle=WebHandle();Assert.Null((await WebCall("intent-create",cookie,new(){["id"]=handle,["data"]=data.DeepClone()})).Error);
        foreach(var pair in new[]{("operationId",Guid.NewGuid().ToString()),("expectedRevision","99"),("action","Review"),("authorityBindingDigest",H("changed"))}){
            var changed=data.DeepClone();changed["command"]![pair.Item1]=pair.Item2;Assert.NotNull((await WebCall("intent-put",cookie,new(){["id"]=handle,["version"]="0",["data"]=changed})).Error);}
        var label=data.DeepClone();label["confirmation"]!["targetAlias"]="Another reviewer";Assert.Equal(ReviewPersistenceError.Denied,(await WebCall("intent-put",cookie,new(){["id"]=handle,["version"]="0",["data"]=label})).Error);
        data["command"]!["mfaAttestationRef"]=WebHandle();data["state"]="Ready";Assert.Null((await WebCall("intent-put",cookie,new(){["id"]=handle,["version"]="0",["data"]=data.DeepClone()})).Error);await LbiCounts(1,1);}
    [ReviewPersistenceDatabaseFact]
    public async Task SwiPopulatedHistoryCannotBeDeletedOrDowngraded(){var(cookie,data)=await WebSetup();Assert.Null((await WebCall("intent-create",cookie,new(){["id"]=WebHandle(),["data"]=data.DeepClone()})).Error);
        await using var db=Owner();await Assert.ThrowsAsync<PostgresException>(()=>db.GetService<IMigrator>().MigrateAsync("20261217122232_ReviewV2LifecyclePersistence"));
        await using var conn=new NpgsqlConnection(owner);await conn.OpenAsync();await using var q=new NpgsqlCommand("DELETE FROM \"ReviewV2SecurityWebRecords\"",conn);Assert.Equal(PostgresErrorCodes.CheckViolation,(await Assert.ThrowsAsync<PostgresException>(()=>q.ExecuteNonQueryAsync())).SqlState);}
    [ReviewPersistenceDatabaseFact]
    public async Task SwiRuntimePrivilegesSeparateTokensFromBrokerAndLedgerWrites(){await SapiSetup();await using var conn=new NpgsqlConnection(sources[ReviewStorageRole.SecurityWebV2]);await conn.OpenAsync();await ReviewPersistencePrivileges.ValidateAsync(conn,schema,ReviewStorageRole.SecurityWebV2);
        foreach(var sql in new[]{"SELECT * FROM \"ReviewAudit\"","SELECT * FROM \"StoreConfigurations\"","SELECT * FROM \"ReviewV2ProofSteps\"","UPDATE \"ReviewAuthorities\" SET \"Active\"=true","INSERT INTO \"ReviewOperations\" DEFAULT VALUES","DELETE FROM \"ReviewV2SecurityWebRecords\"","CREATE TABLE escape(id int)"}){
            await using var q=new NpgsqlCommand(sql,conn);Assert.Equal(PostgresErrorCodes.InsufficientPrivilege,(await Assert.ThrowsAsync<PostgresException>(()=>q.ExecuteNonQueryAsync())).SqlState);}
        foreach(var kind in Enum.GetValues<ReviewStorageRole>().Where(x=>x!=ReviewStorageRole.SecurityWebV2)){await using var other=new NpgsqlConnection(sources[kind]);await other.OpenAsync();await using var q=new NpgsqlCommand("SELECT * FROM \"ReviewV2SecurityWebRecords\"",other);Assert.Equal(PostgresErrorCodes.InsufficientPrivilege,(await Assert.ThrowsAsync<PostgresException>(()=>q.ExecuteNonQueryAsync())).SqlState);}}
    [ReviewPersistenceDatabaseFact]
    public async Task SwiSecretInsertFailureRollsBackSession(){await SapiSetup();await using var before=Owner();var count=await before.Set<ReviewV2SessionRow>().CountAsync();var secrets=await before.Set<ReviewV2SessionSecretRow>().CountAsync();
        await Sql("CREATE FUNCTION fail_swi() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'fixture'; END $$; REVOKE ALL ON FUNCTION fail_swi() FROM PUBLIC; CREATE TRIGGER fail_swi BEFORE INSERT ON \"ReviewV2SessionSecrets\" FOR EACH ROW EXECUTE FUNCTION fail_swi()");
        Assert.Equal(ReviewPersistenceError.Unavailable,(await WebCall("session-create",WebHandle())).Error);await using var after=Owner();Assert.Equal(count,await after.Set<ReviewV2SessionRow>().CountAsync());Assert.Equal(secrets,await after.Set<ReviewV2SessionSecretRow>().CountAsync());}
    [ReviewPersistenceDatabaseFact]
    public async Task SwiPrivateRpcIndependentlyAuthenticatesAndLoadsOnlyLiveServerHeldTokens(){var key=System.Security.Cryptography.RandomNumberGenerator.GetBytes(32);
        await SapiSetup(extra:new Dictionary<string,string>{{"ReviewV2:SecurityConfirmationEnabled","true"},{"ReviewV2:SecurityWebEnabled","true"},{"ConnectionStrings:ReviewV2SecurityWeb",sources[ReviewStorageRole.SecurityWebV2]},{"ReviewV2:SecurityWebKey",Convert.ToHexStringLower(key)}});
        var cookie=WebHandle();Task<System.Net.Http.HttpResponseMessage> Call(string action)=>securityClient.PostAsync("/private/security-web",new StringContent(new JsonObject{["action"]=action,["cookie"]=cookie}.ToJsonString(),Encoding.UTF8,"application/json"));
        Assert.Equal(System.Net.HttpStatusCode.OK,(await Call("session-create")).StatusCode);securityClient.DefaultRequestHeaders.Authorization=null;
        Assert.Equal(System.Net.HttpStatusCode.OK,(await Call("session-load")).StatusCode);await SetGrant(proposer with{Active=false});await SapiError(await Call("session-load"),403,"access_denied");
        Assert.Equal(System.Net.HttpStatusCode.OK,(await Call("session-revoke")).StatusCode);await LbiCounts(0,0);}
}
