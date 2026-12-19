using System.Text;
using Merchora.Application;
using Merchora.Application.ReviewV2;
using Merchora.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;
using static Merchora.Tests.OfflineReviewEligibilityTests;

namespace Merchora.Tests.Live;

public sealed partial class ReviewPersistenceDatabaseTests
{
    private ReviewV2CandidateKeys CandidateKeys()=>new(sessionCipher,proofCipher);
    private DateTimeOffset CbiNow(){var now=clock.GetUtcNow();return new(now.UtcTicks-now.UtcTicks%10,TimeSpan.Zero);}
    private PostgresReviewStore CandidateStore()=>new(sources[ReviewStorageRole.BrokerAcquisitionV2],ReviewStorageRole.BrokerAcquisitionV2,G(1),
        new(securityFactory!.Issuer,securityFactory.PublicIssuer,ReviewV2SecuritySettingsProfile().Audience,ReviewV2SecuritySettingsProfile().Client),TimeSpan.FromMinutes(20),clock);
    private static ReviewV2Profile ReviewV2SecuritySettingsProfile()=>ReviewV2Profile.For(ReviewV2Purpose.SecurityManagement);
    private async Task<ReviewV2LifecycleCommand> CbiSetup(){await SapiSetup();Assert.Equal(System.Net.HttpStatusCode.OK,(await SapiPost(await LbiRequest(ReviewerLifecycleAction.BindIdentity))).StatusCode);
        return await LbiRequest(ReviewerLifecycleAction.ValidateMfa,addProof:false);}
    private Task<ReviewV2BrokerResult> CbiCreate(ReviewV2LifecycleCommand c,ReviewAuthority? actor=null)=>CandidateStore().CreateCandidateChallengeAsync(candidate.Id,SapiBody(c).ToJsonString(),SecurityCaller(actor),Local((actor??proposer).Actor),CandidateKeys());
    private ReviewV2CandidateAuthentication CbiAuthentication()=>new(candidate.Actor,H("genuine-provider-is-NOT-used-in-this-database-fixture"),ReviewV2Profile.For(ReviewV2Purpose.CandidateAttestation).Client,
        ReviewV2Profile.For(ReviewV2Purpose.CandidateAttestation).Audience,VerificationDecisionPolicy.RequiredAssurance,CbiNow(),CbiNow(),CbiNow().AddMinutes(3));
    private async Task<ReviewV2BrokerState> CbiClaim(string handle){var view=await CandidateStore().CandidateChallengeAsync(handle,CandidateKeys(),0);Assert.Null(view.Error);var state=view.State!;
        Assert.Null((await CandidateStore().CandidateChallengeAsync(handle,CandidateKeys(),1,state.Cookie)).Error);Assert.Null((await CandidateStore().CandidateChallengeAsync(handle,CandidateKeys(),2,state.Cookie)).Error);return state;}
    private async Task<string> CbiRoot(ReviewV2LifecycleCommand c){var created=await CbiCreate(c);Assert.Null(created.Error);var state=await CbiClaim(created.Handle!);
        Assert.Null((await CandidateStore().CandidateChallengeAsync(created.Handle!,CandidateKeys(),3,state.Cookie,CbiAuthentication())).Error);return created.Handle!;}
    private Task<ReviewV2BrokerResult> CbiDerive(string handle,bool replace=false,ReviewAuthority? actor=null)=>CandidateStore().CandidateChallengeAsync(handle,CandidateKeys(),4,caller:SecurityCaller(actor),local:Local((actor??proposer).Actor),replace:replace);
    private static ReviewV2LifecycleCommand CbiReference(ReviewV2LifecycleCommand c,string reference){var body=SapiBody(c);body["mfaAttestationRef"]=reference;
        Assert.Null(ReviewV2Wire.ParseRequest(c.Route,"application/json",Encoding.UTF8.GetBytes(body.ToJsonString()),out var parsed));return Assert.IsType<ReviewV2LifecycleCommand>(parsed);}

    [ReviewPersistenceDatabaseFact]
    public async Task CbiChallengeAndReadNeverDispatchOrCreateRoot(){var c=await CbiSetup();var created=await CbiCreate(c);Assert.Null(created.Error);
        var view=await CandidateStore().CandidateChallengeAsync(created.Handle!,CandidateKeys(),0);Assert.Null(view.Error);Assert.Equal(c.OperationId,view.State!.Binding.OperationId);
        await using var db=Owner();Assert.Empty(await db.Set<ReviewV2ProofRootRow>().ToArrayAsync());await LbiCounts(1,1);}

    [ReviewPersistenceDatabaseFact]
    public async Task CbiOperatorSessionAndCookieCannotBeBorrowed(){var c=await CbiSetup();var created=await CbiCreate(c);Assert.Null(created.Error);
        Assert.Equal(ReviewPersistenceError.Denied,(await CandidateStore().CreateCandidateChallengeAsync(candidate.Id,SapiBody(c).ToJsonString(),SecurityCaller(),Local(peer.Actor),CandidateKeys())).Error);
        var profile=ReviewV2Profile.For(ReviewV2Purpose.CandidateAttestation);
        var wrongPurpose=new ReviewV2SessionPin(ReviewV2SessionPin.Version,proposer.Actor,ReviewV2Purpose.CandidateAttestation,profile.Client,SecurityCaller().SessionDigest,
            H("candidate-session-for-same-operator-and-provider-sid"),1,CbiNow().AddSeconds(-1),CbiNow().AddMinutes(3),false);
        await using(var db=Owner()){db.Add(new ReviewV2SessionRow{SessionHash=wrongPurpose.LocalSessionDigest,EnrollmentId=proposer.EnrollmentId,Generation=proposer.Generation,Epoch=1,
            ValidUntil=wrongPurpose.ValidUntil,PinPayload=ReviewSnapshotCodec.Write(wrongPurpose)});await db.SaveChangesAsync();}
        Assert.Equal(ReviewPersistenceError.Denied,(await CandidateStore().CreateCandidateChallengeAsync(candidate.Id,SapiBody(c).ToJsonString(),SecurityCaller(),wrongPurpose.LocalSessionDigest,CandidateKeys())).Error);
        Assert.Equal(ReviewPersistenceError.Denied,(await CandidateStore().CandidateChallengeAsync(created.Handle!,CandidateKeys(),1,H("foreign-cookie"))).Error);
        Assert.Equal(ReviewPersistenceError.Denied,(await CbiDerive(created.Handle!,actor:peer)).Error);await LbiCounts(1,1);}

    [ReviewPersistenceDatabaseFact]
    public async Task CbiConcurrentStartAndCallbackClaimsAreOneShot(){var c=await CbiSetup();var created=await CbiCreate(c);var view=await CandidateStore().CandidateChallengeAsync(created.Handle!,CandidateKeys(),0);
        var starts=await Task.WhenAll(Enumerable.Range(0,2).Select(_=>CandidateStore().CandidateChallengeAsync(created.Handle!,CandidateKeys(),1,view.State!.Cookie)));Assert.Single(starts,x=>x.Error is null);
        var claims=await Task.WhenAll(Enumerable.Range(0,2).Select(_=>CandidateStore().CandidateChallengeAsync(created.Handle!,CandidateKeys(),2,view.State!.Cookie)));Assert.Single(claims,x=>x.Error is null);
        await LbiCounts(1,1);}

    [ReviewPersistenceDatabaseFact]
    public async Task CbiVerifiedRootStepAndLifecycleConsumptionAreSeparate(){var c=await CbiSetup();var handle=await CbiRoot(c);await LbiCounts(1,1);
        var issued=await CbiDerive(handle);Assert.Null(issued.Error);await LbiCounts(1,1);
        Assert.Equal(System.Net.HttpStatusCode.OK,(await SapiPost(CbiReference(c,issued.Handle!))).StatusCode);await LbiCounts(2,2);}

    [ReviewPersistenceDatabaseFact]
    public async Task CbiCallbackDeniesWrongTargetPurposeAndStaleAuthentication(){var c=await CbiSetup();var created=await CbiCreate(c);var state=await CbiClaim(created.Handle!);
        foreach(var fact in new[]{CbiAuthentication() with{Actor=peer.Actor},CbiAuthentication() with{Client="fixture-review-security-web-v2"},CbiAuthentication() with{AuthenticatedAt=CbiNow().AddMinutes(-6)}})
            Assert.Equal(ReviewPersistenceError.Denied,(await CandidateStore().CandidateChallengeAsync(created.Handle!,CandidateKeys(),3,state.Cookie,fact)).Error);
        await using var db=Owner();Assert.Empty(await db.Set<ReviewV2ProofRootRow>().ToArrayAsync());await LbiCounts(1,1);}

    [ReviewPersistenceDatabaseFact]
    public async Task CbiDeliberateReplacementWithdrawsOriginalWithoutChangingOperation(){var c=await CbiSetup();var handle=await CbiRoot(c);var first=await CbiDerive(handle);Assert.Null(first.Error);
        Assert.Equal(ReviewPersistenceError.Conflict,(await CbiDerive(handle)).Error);var replacement=await CbiDerive(handle,true);Assert.Null(replacement.Error);Assert.NotEqual(first.Handle,replacement.Handle);
        Assert.Equal(System.Net.HttpStatusCode.Conflict,(await SapiPost(CbiReference(c,first.Handle!))).StatusCode);Assert.Equal(System.Net.HttpStatusCode.OK,(await SapiPost(CbiReference(c,replacement.Handle!))).StatusCode);await LbiCounts(2,2);
        Assert.NotNull((await CbiDerive(handle,true)).Error);
        await using var stateDb=Owner();var stateRow=await stateDb.Set<ReviewV2ChallengeRow>().SingleAsync(x=>x.ChallengeHash==PostgresReviewStore.BrokerHash(handle));
        var state=CandidateKeys().State.Open<ReviewV2BrokerState>("challenge/"+PostgresReviewStore.BrokerHash(handle),stateRow.Ciphertext);
        Assert.Null((await CandidateStore().CandidateChallengeAsync(handle,CandidateKeys(),5,state.Cookie)).Error);await LbiCounts(2,2);}

    [ReviewPersistenceDatabaseFact]
    public async Task CbiCandidateWithdrawalRevokesOnlyItsUnusedRootSessionAndSteps(){var c=await CbiSetup();var handle=await CbiRoot(c);var issued=await CbiDerive(handle);var state=(await CandidateStore().CandidateChallengeAsync(handle,CandidateKeys(),0)).State!;
        Assert.Null((await CandidateStore().CandidateChallengeAsync(handle,CandidateKeys(),5,state.Cookie)).Error);Assert.Equal(System.Net.HttpStatusCode.Conflict,(await SapiPost(CbiReference(c,issued.Handle!))).StatusCode);
        await using var db=Owner();Assert.False((await db.Set<ReviewV2SessionRow>().SingleAsync(x=>x.SessionHash==Local(proposer.Actor))).Revoked);Assert.True((await db.Set<ReviewV2ProofRootRow>().SingleAsync()).Withdrawn);await LbiCounts(1,1);}

    [ReviewPersistenceDatabaseFact]
    public async Task CbiCurrentSourceAndOperatorRevocationDenyUnusedSteps(){var c=await CbiSetup();var handle=await CbiRoot(c);
        await SetGrant(proposer with{Active=false});Assert.Equal(ReviewPersistenceError.Denied,(await CbiDerive(handle)).Error);await SetGrant(proposer);
        await Sql("UPDATE \"ReviewV2LifecycleSources\" SET \"Withdrawn\"=true,\"WithdrawalEpoch\"=\"WithdrawalEpoch\"+1");Assert.Equal(ReviewPersistenceError.Conflict,(await CbiDerive(handle)).Error);
        await Sql($"REVOKE SELECT ON \"ReviewV2Challenges\" FROM \"review_brokeracquisitionv2_{id}\"");Assert.Equal(ReviewPersistenceError.Unavailable,(await CbiDerive(handle)).Error);
        await Sql($"GRANT SELECT ON \"ReviewV2Challenges\" TO \"review_brokeracquisitionv2_{id}\"");await LbiCounts(1,1);}

    [ReviewPersistenceDatabaseFact]
    public async Task CbiRootInsertionFailureRollsBackSessionAndProof(){var c=await CbiSetup();var created=await CbiCreate(c);var state=await CbiClaim(created.Handle!);
        await using var before=Owner();var sessions=await before.Set<ReviewV2SessionRow>().CountAsync();
        await Sql("CREATE FUNCTION fail_cbi() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'fixture'; END $$; REVOKE ALL ON FUNCTION fail_cbi() FROM PUBLIC; CREATE TRIGGER fail_cbi BEFORE INSERT ON \"ReviewV2ProofRoots\" FOR EACH ROW EXECUTE FUNCTION fail_cbi()");
        Assert.Equal(ReviewPersistenceError.Unavailable,(await CandidateStore().CandidateChallengeAsync(created.Handle!,CandidateKeys(),3,state.Cookie,CbiAuthentication())).Error);
        await using var after=Owner();Assert.Equal(sessions,await after.Set<ReviewV2SessionRow>().CountAsync());Assert.Empty(await after.Set<ReviewV2ProofRootRow>().ToArrayAsync());await LbiCounts(1,1);}

    [ReviewPersistenceDatabaseFact]
    public async Task CbiAdmissionEncryptionAndActualPrivilegesRemainNarrow(){var c=await CbiSetup();ReviewV2BrokerResult? first=null;
        for(var n=0;n<5;n++){var body=SapiBody(c);body["operationId"]=Guid.NewGuid().ToString();var result=await CandidateStore().CreateCandidateChallengeAsync(candidate.Id,body.ToJsonString(),SecurityCaller(),Local(proposer.Actor),CandidateKeys());Assert.Null(result.Error);first??=result;}
        var sixth=SapiBody(c);sixth["operationId"]=Guid.NewGuid().ToString();Assert.Equal(ReviewPersistenceError.Conflict,(await CandidateStore().CreateCandidateChallengeAsync(candidate.Id,sixth.ToJsonString(),SecurityCaller(),Local(proposer.Actor),CandidateKeys())).Error);
        var state=(await CandidateStore().CandidateChallengeAsync(first!.Handle!,CandidateKeys(),0)).State!;await using var db=Owner();var row=await db.Set<ReviewV2ChallengeRow>().SingleAsync(x=>x.ChallengeHash==PostgresReviewStore.BrokerHash(first.Handle!));var ciphertext=row.Ciphertext;Assert.DoesNotContain(state.Verifier,ciphertext);Assert.DoesNotContain(state.Cookie,ciphertext);
        Assert.ThrowsAny<System.Security.Cryptography.CryptographicException>(()=>proofCipher.Open<ReviewV2BrokerState>("challenge/"+row.ChallengeHash,ciphertext));
        await using var conn=new NpgsqlConnection(sources[ReviewStorageRole.BrokerAcquisitionV2]);await conn.OpenAsync();await ReviewPersistencePrivileges.ValidateAsync(conn,schema,ReviewStorageRole.BrokerAcquisitionV2);
        foreach(var sql in new[]{"SELECT * FROM \"ReviewV2SessionSecrets\"","SELECT * FROM \"ReviewAudit\"","SELECT * FROM \"StoreConfigurations\"","UPDATE \"ReviewAuthorities\" SET \"Active\"=true","DELETE FROM \"ReviewV2Consumptions\"","CREATE TABLE escape(id int)"}){
            await using var q=new NpgsqlCommand(sql,conn);Assert.Equal(PostgresErrorCodes.InsufficientPrivilege,(await Assert.ThrowsAsync<PostgresException>(()=>q.ExecuteNonQueryAsync())).SqlState);}
        await LbiCounts(1,1);
    }
}
