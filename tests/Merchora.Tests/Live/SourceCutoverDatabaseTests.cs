using Merchora.Application;
using Merchora.Api;
using Merchora.Application.Sources;
using Merchora.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using System.Net;
using System.Security.Cryptography;
using Xunit;
using static Merchora.Tests.OfflineReviewEligibilityTests;

namespace Merchora.Tests.Live;
public sealed partial class ReviewPersistenceDatabaseTests
{
    private async Task<SourceAdmissionProposal> ManagedParticipant(ReviewAuthority authority,int number,bool first,bool allActions=false){
        var at=clock.GetUtcNow();var f=new OfflineSourceAdmissionTests.Fixture(number);f.Rebase(at);
        SourceEnrollment Configure(SourceEnrollment s)=>s with{TargetIssuers=[authority.Actor.Issuer],Approval=s.Approval with{TargetIssuers=[authority.Actor.Issuer]}};
        f.IdentitySource=Configure(f.IdentitySource);f.ConsentSource=Configure(f.ConsentSource);
        var target=f.Request.Target with{Actor=authority.Actor,Human=f.Request.Target.Human with{Reference=authority.HumanReference},EnrollmentId=authority.EnrollmentId,Generation=authority.Generation,ScopeId=authority.ScopeId};
        f.Request=f.Request with{Target=target};f.Acquisition=f.Acquisition with{Target=target,RequesterHuman=new(G(2),G(80))};f.Identity=f.Identity with{Target=target};f.Consent=f.Consent with{Target=target,IdentityDigest=SourceAdmissionRules.IdentityDigest(f.Identity)!};
        if(allActions)f.Request=f.Request with{Actions=f.Consent.Actions};
        if(first){await SourceSetup(f);clock.Set(at);}else await SourceSeed(f);
        var p=await SourceAdmitted(f);await Cutover().BindAsync(authority,p,sourceCodec);return p;
    }
    private SourceManagedReadProbe ManagedProbe(Func<CancellationToken,Task>? barrier=null,ReviewV2PrivateCodec? codec=null)=>new(sources[ReviewStorageRole.ManagedReader],G(1),new(Issuer,PublicIssuer,"merchora-review-api-v2","fixture-review-web-v2"),clock,codec??sourceCodec,barrier);
    // Uses the existing strict session-bound source service and audited candidate withdrawal.
    private async Task ManagedWithdraw(SourceAdmissionProposal plan){Assert.Null((await(await PrepareManagedWithdrawal(plan))()).Error);}
    private async Task<Func<Task<SourceStoreResult>>> PrepareManagedWithdrawal(SourceAdmissionProposal plan,bool sourceWide=false){
        var target=plan.Bundle.Target;var caller=new SourceStoreCaller(target.Actor,target.Human,new('7',64));var now=clock.GetUtcNow();var permit=Guid.NewGuid();var sid=Guid.NewGuid();var root=plan.Bundle.Dependencies.Pins.Single(x=>x.Key.Kind==SourceDependencyKind.Consent).Key;
        var source=sourceFixture.IdentitySource;if(sourceWide){permit=source.Approval.ApprovalId;root=plan.Bundle.Dependencies.Pins.Single(x=>x.Key.Kind==SourceDependencyKind.Source&&x.Key.Id==source.Id).Key;caller=caller with{Actor=source.Approval.Service,Human=source.Approval.OperatorHuman};}
        var purpose=sourceWide?SourceServicePurpose.Source:SourceServicePurpose.Candidate;
        var scopes=sourceWide?source.Scopes:[G(1)];
        var credential=new SourceServiceCredential(sid,caller.Actor,purpose,new('a',64),new('b',64),now.AddSeconds(-1),now.AddSeconds(-1),now.AddSeconds(119));
        var session=new SourceServiceSession(sid,caller,purpose,credential.TokenIdDigest,credential.CertificateSha256,credential.AuthenticatedAt,now.AddSeconds(-2),now.AddMinutes(2),scopes,[],[new(permit,root)],[]);
        var approval=new SourceWithdrawalPermit(sourceWide?SourceWithdrawalPurpose.SourceSelf:SourceWithdrawalPurpose.CandidateConsent,caller.Actor,caller.Human,permit,scopes,now.AddSeconds(-1),now.AddMinutes(2),sourceWide?source:null,sourceWide?null:target);
        await using(var db=Owner()){db.Add(PostgresSourceStore.ServiceSession(sourceCodec,session));db.Add(SourceStorageCodec.Trust(sourceCodec,SourceStorageCodec.PermitKey(permit),2,approval));await db.SaveChangesAsync();}
        var store=new PostgresSourceStore(sourceConnections[SourceStorageRole.Withdrawal],SourceStorageRole.Withdrawal,[G(1),G(9)],sourceCodec,clock,credential,true);
        var selection=await store.ManifestAsync(caller,permit,root);Assert.Null(selection.Error);var pin=plan.Bundle.Dependencies.Pins.Single(x=>x.Key==root);
        var request=new SourceWithdrawalRequest(SourceAdmissionRules.WithdrawalFormat,Guid.NewGuid(),Guid.NewGuid(),root,pin.Revision,pin.Epoch,sourceWide?"fixture_withdrawal":"fixture_consent_withdrawal",now,selection.Proposal!);
        return ()=>store.WithdrawAsync(caller,permit,request);
    }
    private DisposableSourceCutover Cutover()=>new(owner);
    private async Task<List<string>> CreatePrivateAndLegacyProfiles(bool includePrivate = true){
        var retire=new List<string>();
        if (includePrivate) foreach(var kind in Enum.GetValues<ReviewV2PrivateRole>()){
            var name="review_private_"+kind.ToString().ToLowerInvariant()+"_"+id;roles.Add(name);var password=Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));await Sql($"CREATE ROLE \"{name}\" LOGIN NOINHERIT PASSWORD '{password}'");
            await using var c=new NpgsqlConnection(owner);await c.OpenAsync();await ReviewV2LifecyclePrivileges.GrantAsync(c,schema,name,kind);retire.Add(name);
        }
        foreach(var kind in new[]{"reader","writer","receipt"}){
            var name="verification_"+kind+"_"+id;
            roles.Add(name);
            var password = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
            await Sql($"CREATE ROLE \"{name}\" LOGIN NOINHERIT PASSWORD '{password}'");
            verificationProfiles.Add(new NpgsqlConnectionStringBuilder(owner) { Username = name, Password = password }.ConnectionString);
            await using var c=new NpgsqlConnection(owner);await c.OpenAsync();
            if(kind=="reader")await VerificationRuntimePrivileges.GrantReadOnlyAsync(c,schema,name);else if(kind=="writer")await VerificationRuntimePrivileges.GrantAsync(c,schema,name);else await VerificationRuntimePrivileges.GrantReceiptReadOnlyAsync(c,schema,name);retire.Add(name);
        }
        return retire;
    }
    private async Task StageOwnedPaths(SourceApiState state){
        var retire=RetireReviews().ToList();
        retire.AddRange(await CreatePrivateAndLegacyProfiles());
        retire.AddRange(new[]{SourceStorageRole.Reader,SourceStorageRole.Materializer,SourceStorageRole.AuditReader}.Select(k=>new NpgsqlConnectionStringBuilder(sourceConnections[k]).Username!));
        await Cutover().StageAsync(G(1),G(9800),retire);
        // No review/BFF/worker processes are started in this owned source-only stack.
        // Exercise both read and mutation routes with a genuine current operator client;
        // no method can dispatch a retired controller or recover a session/intent here.
        using var client=state.Host.Client(SourceServicePurpose.Operator);
        foreach(var path in new[]{"/api/admin/v2/seller-verifications","/api/admin/v2/security","/private/review-v2/candidate","/private/review-v2/sessions","/admin","/admin/review-v2","/admin/security","/api/admin/seller-verifications","/private/review-v2/input","/private/review-v2/outbox","/private/review-v2/recovery"}){
            using var get=await client.GetAsync(path);Assert.Equal(HttpStatusCode.NotFound,get.StatusCode);using var post=await client.PostAsync(path,new StringContent("{}"));Assert.Equal(HttpStatusCode.NotFound,post.StatusCode);
        }
        foreach(var p in Enum.GetValues<SourceDepPath>())await Cutover().ObserveAsync(G(1),new(p,SourceCutoverInventory.Required(p),p==SourceDepPath.SourceAdmission?SourcePathDisposition.Guarded:SourcePathDisposition.Fenced,SourceStorageCodec.Hash("owned-source-stack/"+id+"/"+p)));
        var readiness=await Cutover().InspectAsync(G(1));Assert.True(readiness.Complete);Assert.False(readiness.ManagedEnabled);
    }
    private string[] RetireReviews()=>Enum.GetValues<ReviewStorageRole>().Where(x=>x!=ReviewStorageRole.ManagedReader).Select(x=>new NpgsqlConnectionStringBuilder(sources[x]).Username!).ToArray();
    private Task Stage(Guid? run=null)=>Cutover().StageAsync(G(1),run??G(9800),RetireReviews());
    private async Task ObserveAll(){foreach(var p in Enum.GetValues<SourceDepPath>())await Cutover().ObserveAsync(G(1),new(p,SourceCutoverInventory.Required(p),SourcePathDisposition.Fenced,SourceStorageCodec.Hash("owned-credential-fence/"+p)));}
    [ReviewPersistenceDatabaseFact] public async Task ScvStagingIsOffIncompleteAndExactRetry(){await Stage();await Stage();var r=await Cutover().InspectAsync(G(1));Assert.False(r.Complete||r.ManagedEnabled);Assert.Equal(15,r.Missing.Length);await using var db=Owner();Assert.Single(await db.Set<SourceManagedScopeRow>().ToArrayAsync());Assert.All(await db.Set<SourceCutoverRoleRow>().ToArrayAsync(),x=>Assert.True(x.Drained));Assert.Equal(baseline,await BusinessSnapshot());}
    [ReviewPersistenceDatabaseFact] public async Task ScvConcurrentExactStageRetainsOneRunAndMonotonicDrain(){await Task.WhenAll(Stage(),Stage());await using var db=Owner();Assert.Single(await db.Set<SourceManagedScopeRow>().ToArrayAsync());Assert.Equal(RetireReviews().Length,await db.Set<SourceCutoverRoleRow>().CountAsync(x=>x.Drained));Assert.False((await Cutover().InspectAsync(G(1))).ManagedEnabled);}
    [ReviewPersistenceDatabaseFact] public async Task ScvRawMarkerWithoutQuarantineCompanionCannotCommit(){await using var db=Owner();db.Add(new SourceManagedScopeRow{ScopeId=G(1),RunId=G(9800),Digest=new('a',64),RecordedAt=clock.GetUtcNow()});await Assert.ThrowsAsync<DbUpdateException>(()=>db.SaveChangesAsync());await using var fresh=Owner();Assert.Empty(await fresh.Set<SourceManagedScopeRow>().ToArrayAsync());}
    [ReviewPersistenceDatabaseFact] public async Task ScvChangedRunCannotAdoptQuarantine(){await Stage();await Assert.ThrowsAsync<InvalidOperationException>(()=>Stage(G(9801)));Assert.False((await Cutover().InspectAsync(G(1))).ManagedEnabled);}
    [ReviewPersistenceDatabaseFact] public async Task ScvExactRoleInventoryRejectsForeignAndBroadNames(){foreach(var names in new[]{new[]{"postgres"},new[]{"review_reader_foreign"},new[]{RetireReviews()[0],RetireReviews()[0]},Array.Empty<string>()})await Assert.ThrowsAsync<ArgumentException>(()=>Cutover().StageAsync(G(1),G(9800),names));await using var db=Owner();Assert.Empty(await db.Set<SourceManagedScopeRow>().ToArrayAsync());}
    [ReviewPersistenceDatabaseFact] public async Task ScvExistingCredentialConnectionsAreDrainedAndNewLoginsFail(){await using var old=new NpgsqlConnection(sources[ReviewStorageRole.Reader]);await old.OpenAsync();await Stage();await Assert.ThrowsAnyAsync<NpgsqlException>(async()=>{await using var q=new NpgsqlCommand("SELECT 1",old);await q.ExecuteScalarAsync();});await Assert.ThrowsAnyAsync<NpgsqlException>(async()=>{await using var fresh=new NpgsqlConnection(sources[ReviewStorageRole.Reader]);await fresh.OpenAsync();});}
    [ReviewPersistenceDatabaseFact] public async Task ScvAllReviewProfilesLoseSchemaTableAndColumnAccess(){var role=RetireReviews()[0];await Sql($"GRANT SELECT (\"OperationId\") ON \"ReviewOperations\" TO \"{role}\"");await Stage();await using var c=new NpgsqlConnection(owner);await c.OpenAsync();foreach(var name in RetireReviews()){await using var q=new NpgsqlCommand("SELECT NOT rolcanlogin AND NOT has_schema_privilege(oid,@schema,'USAGE') FROM pg_roles WHERE rolname=@role",c);q.Parameters.AddWithValue("schema",schema);q.Parameters.AddWithValue("role",name);Assert.Equal(true,await q.ExecuteScalarAsync());}}
    [ReviewPersistenceDatabaseFact] public async Task ScvFailedRetirementLeavesCommittedDenyMarker(){var missing="review_private_outbox_"+id;await Assert.ThrowsAsync<InvalidOperationException>(()=>Cutover().StageAsync(G(1),G(9800),[missing]));await using var c=new NpgsqlConnection(sources[ReviewStorageRole.Reader]);await c.OpenAsync();await Assert.ThrowsAsync<InvalidOperationException>(()=>ReviewPersistencePrivileges.ValidateAsync(c,schema,ReviewStorageRole.Reader));Assert.False((await Cutover().InspectAsync(G(1))).Complete);}
    [ReviewPersistenceDatabaseFact] public async Task ScvFailedRetirementCanResumeOnlyOriginalInventory(){var role="review_private_outbox_"+id;await Assert.ThrowsAsync<InvalidOperationException>(()=>Cutover().StageAsync(G(1),G(9800),[role]));await Sql($"CREATE ROLE \"{role}\" LOGIN NOINHERIT");roles.Add(role);await Cutover().StageAsync(G(1),G(9800),[role]);await using var db=Owner();Assert.True((await db.Set<SourceCutoverRoleRow>().SingleAsync()).Drained);}
    [ReviewPersistenceDatabaseFact] public async Task ScvReadinessIsImmutableEvidenceAndNeverActivation(){await Stage();await ObserveAll();var r=await Cutover().InspectAsync(G(1));Assert.True(r.Complete);Assert.False(r.ManagedEnabled);await ObserveAll();await Assert.ThrowsAsync<InvalidOperationException>(()=>Cutover().ObserveAsync(G(1),new(SourceDepPath.Outbox,SourceCutoverInventory.Required(SourceDepPath.Outbox),SourcePathDisposition.Fenced,new('b',64))));}
    [ReviewPersistenceDatabaseFact] public async Task ScvRoleReenableOrLostCompanionInvalidatesReadiness(){await Stage();await ObserveAll();await Sql($"ALTER ROLE \"{RetireReviews()[0]}\" LOGIN");Assert.False((await Cutover().InspectAsync(G(1))).Complete);await Stage();await Sql($"COMMENT ON SCHEMA \"{schema}\" IS NULL");Assert.False((await Cutover().InspectAsync(G(1))).Complete);}
    [ReviewPersistenceDatabaseFact] public async Task ScvRawActivationHistoryRewriteAndDowngradeAreRejected(){await Stage();foreach(var sql in new[]{"UPDATE \"SourceManagedScopes\" SET \"Enabled\"=true","DELETE FROM \"SourceManagedScopes\"","UPDATE \"SourceCutoverRoles\" SET \"Drained\"=false"})await Assert.ThrowsAsync<PostgresException>(()=>Sql(sql));await using var db=Owner();var migrations=(await db.Database.GetAppliedMigrationsAsync()).ToArray();await Assert.ThrowsAsync<PostgresException>(()=>db.GetService<IMigrator>().MigrateAsync(migrations.TakeWhile(m=>!m.EndsWith("_SourceStagedCutover",StringComparison.Ordinal)).Last()));Assert.False(db.Database.HasPendingModelChanges());}
    [ReviewPersistenceDatabaseFact] public async Task ScvEmptyMigrationDownAndUpIsRepeatable(){await using var db=Owner();var migrations=(await db.Database.GetAppliedMigrationsAsync()).ToArray();await db.GetService<IMigrator>().MigrateAsync(migrations.TakeWhile(m=>!m.EndsWith("_SourceStagedCutover",StringComparison.Ordinal)).Last());await db.Database.MigrateAsync();Assert.False(db.Database.HasPendingModelChanges());}
    [ReviewPersistenceDatabaseFact] public async Task ScvUnregisteredManagedProbeDeniesMissingBindingAndWrongKey(){await Stage();var probe=new SourceManagedReadProbe(sources[ReviewStorageRole.ManagedReader],G(1),new(Issuer,PublicIssuer,"merchora-review-api-v2","fixture-review-web-v2"),clock,sourceCodec);Assert.NotNull((await probe.ReadAsync(V2Route("/review-context","GET"),V2Caller())).Error);}
    [ReviewPersistenceDatabaseFact] public async Task ScvManagedReadChecksExactCurrentSourceAndAuthority(){await MapV2();var p=await ManagedParticipant(completer,10,true);await Stage();var route=V2Route("/review-context","GET");Assert.Null((await ManagedProbe().ReadAsync(route,V2Caller())).Error);Assert.NotNull((await ManagedProbe(codec:new(new byte[32],"session")).ReadAsync(route,V2Caller())).Error);Assert.NotNull((await ManagedProbe().ReadAsync(route,V2Caller(decider))).Error);await ManagedWithdraw(p);Assert.NotNull((await ManagedProbe().ReadAsync(route,V2Caller())).Error);await SourceCounts(1,1);}
    [ReviewPersistenceDatabaseFact] public async Task ScvWithdrawalBeforeFinalSnapshotDiscardsBufferedPrivateRead(){await MapV2();var p=await ManagedParticipant(completer,10,true);await Stage();var reached=false;var probe=ManagedProbe(async _=>{reached=true;await ManagedWithdraw(p);});Assert.NotNull((await probe.ReadAsync(V2Route("/review-context","GET"),V2Caller())).Error);Assert.True(reached);await SourceCounts(1,1);}
    [ReviewPersistenceDatabaseFact] public async Task ScvKnownCompletionAndOriginalReceiptRequireActorAndCompleterDependencies(){await MapV2();var q=await V2Request();Assert.True((await V2Store(ReviewStorageRole.Completion).CompleteV2Async(q,V2Caller())).Succeeded);var p=await ManagedParticipant(completer,10,true);await ManagedParticipant(decider,11,false);await Stage();var completion=V2Route("/completions/"+q.CompletionId+"/context","GET");var receipt=V2Route("/operations/"+q.OperationId,"GET");Assert.Null((await ManagedProbe().ReadAsync(completion,V2Caller(decider))).Error);Assert.Null((await ManagedProbe().ReadAsync(receipt,V2Caller())).Error);await ManagedWithdraw(p);Assert.NotNull((await ManagedProbe().ReadAsync(completion,V2Caller(decider))).Error);Assert.NotNull((await ManagedProbe().ReadAsync(receipt,V2Caller())).Error);}
    [ReviewPersistenceDatabaseFact] public async Task ScvOwnedAllPathFencesKeepStrictSourceWithdrawalAndAuditWorking(){await using var s=await SourceApiSetup();await StageOwnedPaths(s);var r=await SourceApiPreview(s,SourceServicePurpose.Candidate);using var c=s.Host.Client(SourceServicePurpose.Candidate);using var yes=await SourcePost(c,"withdraw",new SourceWithdrawCommand(s.CandidatePermit,r,true));Assert.Equal(HttpStatusCode.OK,yes.StatusCode);using var replay=await SourcePost(c,"withdraw",new SourceWithdrawCommand(s.CandidatePermit,r,true));Assert.Equal(HttpStatusCode.Forbidden,replay.StatusCode);await SourceCounts(3,1);Assert.False((await SourceStore(SourceStorageRole.Reader).ReadGuardAsync([])).Allowed);}
}
