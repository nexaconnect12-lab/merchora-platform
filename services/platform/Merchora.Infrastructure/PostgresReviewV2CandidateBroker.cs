using System.Security.Cryptography;
using System.Text;
using Merchora.Application;
using Merchora.Application.ReviewV2;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Merchora.Infrastructure;

public sealed record ReviewV2BrokerOperator(IdentityKey Actor, string ProviderSessionDigest, string Assurance, DateTimeOffset AuthenticatedAt,
    DateTimeOffset IssuedAt, DateTimeOffset ExpiresAt, string[] Roles)
{
    public static ReviewV2BrokerOperator From(ReviewV2CallerFacts caller) => new(caller.Actor, caller.SessionDigest, caller.Assurance,
        caller.AuthenticatedAt, caller.IssuedAt, caller.ExpiresAt, new[] { (ReviewCapability.ManageEnrollment,"review.enrollment.manage"),
            (ReviewCapability.ApproveEnrollment,"review.enrollment.approve"), (ReviewCapability.SuspendAuthority,"review.authority.deny") }
            .Where(x=>caller.Roles.Capabilities.HasFlag(x.Item1)).Select(x=>x.Item2).ToArray());
    public ReviewV2CallerFacts Facts() { if(!ReviewV2RoleMapping.TryMap(ReviewV2Purpose.SecurityManagement,Roles,out var roles)) throw new InvalidOperationException();
        var p=ReviewV2Profile.For(ReviewV2Purpose.SecurityManagement);return new(Actor,ReviewV2Purpose.SecurityManagement,p.Client,p.Audience,ProviderSessionDigest,Assurance,AuthenticatedAt,IssuedAt,ExpiresAt,roles!); }
    public override string ToString()=>nameof(ReviewV2BrokerOperator);
}
public sealed record ReviewV2BrokerState(ReviewV2BrokerOperator Operator, string OperatorSessionHash, string CommandJson, ReviewV2ProofBinding Binding,
    string SessionDigest, string SourceDigest, string Cookie, string Verifier, string Nonce, DateTimeOffset CreatedAt)
{ public override string ToString()=>nameof(ReviewV2BrokerState); }
public sealed record ReviewV2CandidateKeys(ReviewV2PrivateCodec State, ReviewV2PrivateCodec Proof)
{ public override string ToString()=>nameof(ReviewV2CandidateKeys); }
public sealed record ReviewV2BrokerResult(ReviewPersistenceError? Error, string? Handle=null, ReviewV2BrokerState? State=null)
{ public override string ToString()=>nameof(ReviewV2BrokerResult); }

public sealed partial class PostgresReviewStore
{
    public static string BrokerHandle()=>Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+','-').Replace('/','_');
    public static string BrokerHash(string value)=>Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    private static ReviewV2LifecycleCommand BrokerCommand(string json, Guid enrollment)
    {
        if(!ReviewV2Wire.TryRoute("POST",$"/api/admin/v2/reviewer-enrollments/{enrollment:D}/transitions",out var route) ||
            ReviewV2Wire.ParseRequest(route!,"application/json",Encoding.UTF8.GetBytes(json),out var command) is not null || command is not ReviewV2LifecycleCommand c ||
            c.Action is not (ReviewerLifecycleAction.ValidateMfa or ReviewerLifecycleAction.Review or ReviewerLifecycleAction.Activate) || c.ReasonCode!="fixture_lifecycle") throw new ArgumentException();
        return c;
    }
    private sealed record BrokerContext(ReviewerEnrollment Enrollment, ReviewAuthority Target, ReviewParticipant Participant, ReviewV2SessionPin Session,
        ReviewV2SourcePin Source, ReviewV2ContainmentPin Containment, ReviewV2LifecyclePins Pins, ReviewV2CaseDecisionPermission Decisions,
        ReviewV2IndependentReviewPin? Review, ReviewAuthority? Proposer, ReviewAuthority? Reviewer);
    private async Task<BrokerContext> BrokerContextAsync(PlatformDbContext db, ReviewV2LifecycleCommand command, ReviewV2CallerFacts caller,string local,CancellationToken ct)
    {
        if(caller.Purpose!=ReviewV2Purpose.SecurityManagement || !ReviewV2Syntax.Digest(local) || await Scope(db,true,ct) is null)throw new UnauthorizedAccessException();
        var initial=await db.Set<ReviewEnrollmentRow>().AsNoTracking().SingleAsync(x=>x.Id==command.Route.EnrollmentId&&x.ScopeId==scopeId,ct);
        var candidate=ReviewSnapshotCodec.Read<ReviewerEnrollment>(initial.Payload);
        var actors=new[]{caller.Actor,candidate.Actor,candidate.ProposedBy}.Concat(candidate.IndependentReview is {} review? [review.Actor]:Array.Empty<IdentityKey>());
        var authorities=await Authorities(db,actors,null,ct);
        var fence=await db.Set<ReviewV2SubjectFenceRow>().FromSqlInterpolated($"SELECT * FROM \"ReviewV2SubjectFences\" WHERE \"Issuer\"={candidate.Actor.Issuer} AND \"Subject\"={candidate.Actor.Subject} FOR SHARE").SingleAsync(ct);
        var containment=await db.Set<ReviewV2ContainmentRow>().FromSqlInterpolated($"SELECT * FROM \"ReviewV2Containments\" WHERE \"EnrollmentId\"={candidate.Id} FOR SHARE").SingleAsync(ct);
        var row=await db.Set<ReviewEnrollmentRow>().FromSqlInterpolated($"SELECT * FROM \"ReviewEnrollments\" WHERE \"Id\"={candidate.Id} FOR SHARE").SingleAsync(ct);
        var enrolled=ReviewSnapshotCodec.Read<ReviewerEnrollment>(row.Payload);
        if(enrolled.Actor!=candidate.Actor||enrolled.ProposedBy!=candidate.ProposedBy||enrolled.IndependentReview?.Actor!=candidate.IndependentReview?.Actor||row.Generation!=command.Generation||row.Revision!=command.ExpectedRevision||
            !await db.Set<ReviewV2LifecycleStateRow>().AnyAsync(x=>x.EnrollmentId==row.Id&&x.Generation==row.Generation,ct))throw new InvalidOperationException();
        var sessionRows=await db.Set<ReviewV2SessionRow>().FromSqlInterpolated($"SELECT * FROM \"ReviewV2Sessions\" WHERE \"SessionHash\"={local} OR (\"EnrollmentId\"={row.Id} AND \"Generation\"={row.Generation}) ORDER BY \"SessionHash\" COLLATE \"C\" FOR UPDATE").ToArrayAsync(ct);
        var sr=sessionRows.Single(x=>x.SessionHash==local);
        var session=SessionPin(sr);var actor=authorities[caller.Actor]??throw new UnauthorizedAccessException();var target=authorities[enrolled.Actor]??throw new InvalidOperationException();
        var participant=new ReviewParticipant(new(caller.Actor,caller.Audience,caller.Client,caller.Assurance,caller.AuthenticatedAt,caller.IssuedAt,caller.ExpiresAt,true,true,VerificationPermission.None),caller.Roles.Capabilities,actor);
        var required=command.Action==ReviewerLifecycleAction.Review?ReviewCapability.ApproveEnrollment:ReviewCapability.ManageEnrollment;
        var allowedEdge=command.Action switch{ReviewerLifecycleAction.ValidateMfa=>enrolled.State is ReviewerEnrollmentState.IdentityBound or ReviewerEnrollmentState.Suspended,
            ReviewerLifecycleAction.Review=>enrolled.State==ReviewerEnrollmentState.MfaValidated,_=>enrolled.State==ReviewerEnrollmentState.IndependentlyReviewed};
        var proposer=authorities[enrolled.ProposedBy];
        if(!allowedEdge||!trust.Current(proposer,scopeId,ReviewCapability.ManageEnrollment,Now())||enrolled.Actor==enrolled.ProposedBy||enrolled.HumanReference==enrolled.ProposerHumanReference||
            command.Action==ReviewerLifecycleAction.Review&&(actor.Actor==enrolled.ProposedBy||actor.HumanReference==enrolled.ProposerHumanReference))throw new UnauthorizedAccessException();
        var sourceRow=await db.Set<ReviewV2LifecycleSourceRow>().FromSqlInterpolated($"SELECT * FROM \"ReviewV2LifecycleSources\" WHERE \"EnrollmentId\"={row.Id} FOR SHARE").SingleAsync(ct);
        var source=ReviewSnapshotCodec.Read<ReviewV2SourcePin>(sourceRow.PinPayload);var now=Now();
        if(sr.EnrollmentId!=actor.EnrollmentId||sr.Generation!=actor.Generation||session.Actor!=caller.Actor||session.Purpose!=ReviewV2Purpose.SecurityManagement||session.Client!=caller.Client||
            session.ProviderSessionDigest!=caller.SessionDigest||!ReviewV2LifecycleFacts.LiveSession(session,now)||
            !trust.Acting(participant,scopeId,required,now)||actor.Actor==enrolled.Actor||actor.HumanReference==enrolled.HumanReference)throw new UnauthorizedAccessException();
        var cp=new ReviewV2ContainmentPin(containment.Id,containment.Version,enrolled.Actor,row.Id,row.Generation,containment.PlanDigest,containment.RecoveryBlocked||fence.RecoveryBlocked);
        var grant=await db.Set<ReviewV2DecisionGrant>().AsNoTracking().SingleOrDefaultAsync(x=>x.EnrollmentId==row.Id,ct);
        var decisions=(ReviewV2CaseDecisionPermission)(grant?.Permissions??0);
        if(sourceRow.Version!=source.Version||sourceRow.WithdrawalEpoch!=source.WithdrawalEpoch||sourceRow.Withdrawn!=source.Withdrawn||sourceRow.Generation!=row.Generation||
            !ReviewV2LifecycleFacts.CurrentSource(source,now)||!ReviewV2LifecycleFacts.TryAuthority(enrolled,target,source,cp,out var pins,decisions)||pins!.ContextDigest!=command.AuthorityBindingDigest||
            await db.Set<ReviewOperationRow>().AnyAsync(x=>x.OperationId==command.OperationId,ct))throw new InvalidOperationException();
        var managed=await db.Set<ReviewV2LifecycleStateRow>().SingleAsync(x=>x.EnrollmentId==row.Id,ct);
        return new(enrolled,target,participant,session,source,cp,pins,decisions,managed.ReviewPinPayload is null?null:ReviewSnapshotCodec.Read<ReviewV2IndependentReviewPin>(managed.ReviewPinPayload),
            authorities[enrolled.ProposedBy],enrolled.IndependentReview is {} independent?authorities[independent.Actor]:null);
    }
    private async Task<ReviewV2BrokerResult> BrokerWrite(Guid operation,Func<PlatformDbContext,CancellationToken,Task<ReviewV2BrokerResult>> action,CancellationToken ct)
    {
        if(role!=ReviewStorageRole.BrokerAcquisitionV2)return new(ReviewPersistenceError.Denied);
        using var deadline=CancellationTokenSource.CreateLinkedTokenSource(ct);deadline.CancelAfter(TimeSpan.FromSeconds(10));ct=deadline.Token;
        try{
            await using var db=Context();await db.Database.OpenConnectionAsync(ct);await ReviewPersistencePrivileges.ValidateAsync((NpgsqlConnection)db.Database.GetDbConnection(),schema,role,ct);
            await using var tx=await db.Database.BeginTransactionAsync(ct);await db.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout='2s'; SET LOCAL statement_timeout='5s'",ct);
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({"candidate-broker/"+schema},0))",ct);
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({operation.ToString("D")},0))",ct);
            var result=await action(db,ct);if(result.Error is null){await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);}return result;
        }catch(UnauthorizedAccessException){return new(ReviewPersistenceError.Denied);}
        catch(Exception e)when(e is NpgsqlException or DbUpdateException or OperationCanceledException){return new(ReviewPersistenceError.Unavailable);}
        catch(Exception e)when(e is InvalidOperationException or ArgumentException or System.Text.Json.JsonException or CryptographicException){return new(ReviewPersistenceError.Conflict);}
    }
    public Task<ReviewV2BrokerResult> CreateCandidateChallengeAsync(Guid enrollment,string commandJson,ReviewV2CallerFacts caller,string local,ReviewV2CandidateKeys keys,CancellationToken ct=default)
    {
        ReviewV2LifecycleCommand command;try{command=BrokerCommand(commandJson,enrollment);}catch{return Task.FromResult(new ReviewV2BrokerResult(ReviewPersistenceError.Invalid));}
        return BrokerWrite(command.OperationId,async(db,token)=>{
            var context=await BrokerContextAsync(db,command,caller,local,token);var now=Now();
            if(!ReviewV2Canonical.TryCommand(command,caller.Actor,out var digest))throw new ArgumentException();
            var live=db.Set<ReviewV2ChallengeRow>().Where(x=>!x.Withdrawn&&x.ValidUntil>now);
            if(await live.CountAsync(token)>=100||await live.CountAsync(x=>x.OperatorSessionHash==local,token)>=20||await live.AnyAsync(x=>x.BindingDigest==digest&&x.OperatorSessionHash==local,token))return new(ReviewPersistenceError.Conflict);
            // Persistent admission history remains after expiry/withdrawal; no uncertain work is evicted.
            var recentRows=await db.Set<ReviewV2ChallengeRow>().Where(x=>x.OperatorSessionHash==local&&x.ValidUntil>now.AddSeconds(-60)).AsNoTracking().ToArrayAsync(token);
            var recent=recentRows.Count(x=>keys.State.Open<ReviewV2BrokerState>("challenge/"+x.ChallengeHash,x.Ciphertext).CreatedAt>=now.AddSeconds(-60));
            if(recent>=5)return new(ReviewPersistenceError.Conflict);
            var handle=BrokerHandle();var hash=BrokerHash(handle);var until=new[]{now.AddSeconds(120),context.Session.ValidUntil,context.Source.ValidUntil,caller.ExpiresAt,caller.AuthenticatedAt.AddMinutes(5)}.Min();
            if(until<=now)throw new InvalidOperationException();
            var binding=new ReviewV2ProofBinding(caller.Actor,caller.SessionDigest,context.Enrollment.Actor,context.Enrollment.HumanReference,scopeId,enrollment,command.Generation,command.ExpectedRevision,command.AuthorityBindingDigest,command.OperationId,command.Action,digest!);
            var state=new ReviewV2BrokerState(ReviewV2BrokerOperator.From(caller),local,commandJson,binding,ReviewV2LifecycleFacts.SessionDigest(context.Session)!,ReviewV2LifecycleFacts.SourceDigest(context.Source)!,BrokerHandle(),BrokerHandle(),BrokerHandle(),now);
            db.Add(new ReviewV2ChallengeRow{ChallengeHash=hash,EnrollmentId=enrollment,Generation=command.Generation,OperatorSessionHash=local,BindingDigest=digest!,ValidUntil=until,Ciphertext=keys.State.Seal("challenge/"+hash,state)});
            return new(null,handle);
        },ct);
    }

    // Phase 0 view, 1 explicit consent/start, 2 one-shot callback claim, 3 verified callback, 4 private derive, 5 withdraw.
    // OIDC exchange occurs BETWEEN 2 and 3: no database lock is held during provider I/O.
    public async Task<ReviewV2BrokerResult> CandidateChallengeAsync(string handle,ReviewV2CandidateKeys keys,int phase,string? cookie=null,
        ReviewV2CandidateAuthentication? authentication=null,ReviewV2CallerFacts? caller=null,string? local=null,bool replace=false,CancellationToken ct=default)
    {
        if(role!=ReviewStorageRole.BrokerAcquisitionV2||!ReviewV2AttestationReference.TryParse(handle,out _)||phase is <0 or >5)return new(ReviewPersistenceError.Invalid);
        ReviewV2BrokerState state;
        try{await using var read=Context();var hash=BrokerHash(handle);var row=await read.Set<ReviewV2ChallengeRow>().AsNoTracking().SingleAsync(x=>x.ChallengeHash==hash,ct);
            state=keys.State.Open<ReviewV2BrokerState>("challenge/"+hash,row.Ciphertext);}
        catch(Exception e)when(e is NpgsqlException or DbUpdateException or OperationCanceledException){return new(ReviewPersistenceError.Unavailable);}
        catch{return new(ReviewPersistenceError.Conflict);}
        return await BrokerWrite(state.Binding.OperationId,async(db,token)=>{
            var command=BrokerCommand(state.CommandJson,state.Binding.EnrollmentId);
            if(phase==4&&(caller is null||caller.Actor!=state.Operator.Actor||caller.SessionDigest!=state.Operator.ProviderSessionDigest||local!=state.OperatorSessionHash))throw new UnauthorizedAccessException();
            if(phase is 1 or 2 or 3 or 5 && (cookie is null||!CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(cookie),Encoding.UTF8.GetBytes(state.Cookie))))throw new UnauthorizedAccessException();
            if(phase==5)return await WithdrawCandidate(db,state,BrokerHash(handle),token);
            var context=await BrokerContextAsync(db,command,caller??state.Operator.Facts(),state.OperatorSessionHash,token);
            var hash=BrokerHash(handle);var row=await db.Set<ReviewV2ChallengeRow>().FromSqlInterpolated($"SELECT * FROM \"ReviewV2Challenges\" WHERE \"ChallengeHash\"={hash} FOR UPDATE").SingleAsync(token);
            var roots=await db.Set<ReviewV2ProofRootRow>().FromSqlInterpolated($"SELECT * FROM \"ReviewV2ProofRoots\" WHERE \"ChallengeHash\"={hash} ORDER BY \"Id\" FOR UPDATE").ToArrayAsync(token);
            var now=Now();
            if(row.Withdrawn||row.ValidUntil<=now||row.OperatorSessionHash!=state.OperatorSessionHash||row.BindingDigest!=state.Binding.CommandDigest||
                context.Pins.ContextDigest!=state.Binding.AuthorityBindingDigest||state.SourceDigest!=ReviewV2LifecycleFacts.SourceDigest(context.Source)||state.SessionDigest!=ReviewV2LifecycleFacts.SessionDigest(context.Session))throw new InvalidOperationException();
            if(phase==0)return new(null,State:state);
            if(phase is 1 or 2){if(row.Attempts!=phase-1||roots.Length!=0)throw new InvalidOperationException();row.Attempts=phase;return new(null,State:state);}
            if(phase==3){
                if(row.Attempts!=2||roots.Length!=0||!ReviewV2CandidateChecks.Authentication(authentication,now)||authentication!.Actor!=context.Enrollment.Actor||
                    authentication.AuthenticatedAt.ToUnixTimeSeconds()<state.CreatedAt.ToUnixTimeSeconds()||context.Enrollment.ReauthenticateAfter is {} denied&&authentication.AuthenticatedAt<=denied)throw new UnauthorizedAccessException();
                if(await db.Set<ReviewV2ProofRootRow>().CountAsync(x=>!x.Withdrawn&&x.ValidUntil>now,token)>=100||
                    await db.Set<ReviewV2ProofRootRow>().CountAsync(x=>x.EnrollmentId==row.EnrollmentId&&!x.Withdrawn&&x.ValidUntil>now,token)>=20)throw new InvalidOperationException();
                var until=new[]{authentication.ExpiresAt,authentication.AuthenticatedAt.AddMinutes(5),context.Source.ValidUntil}.Min();
                var profile=ReviewV2Profile.For(ReviewV2Purpose.CandidateAttestation);
                var candidateSession=new ReviewV2SessionPin(ReviewV2SessionPin.Version,authentication.Actor,ReviewV2Purpose.CandidateAttestation,profile.Client,authentication.ProviderSessionDigest,
                    BrokerHash(BrokerHandle()),1,authentication.IssuedAt,until,false);
                db.Add(new ReviewV2SessionRow{SessionHash=candidateSession.LocalSessionDigest,EnrollmentId=row.EnrollmentId,Generation=row.Generation,Epoch=1,ValidUntil=until,PinPayload=ReviewSnapshotCodec.Write(candidateSession)});
                var root=new ReviewV2MfaRoot(Guid.NewGuid(),authentication.Actor,context.Enrollment.HumanReference,scopeId,row.EnrollmentId,row.Generation,
                    ReviewV2LifecycleFacts.SessionDigest(candidateSession)!,state.SourceDigest,BrokerHash("consent/"+hash+"/"+state.Binding.CommandDigest),[command.Action],profile.Client,profile.Audience,
                    authentication.Assurance,authentication.AuthenticatedAt,authentication.IssuedAt,authentication.ExpiresAt,now,until,false);
                if(!ReviewV2LifecycleFacts.Root(root,context.Source,now))throw new InvalidOperationException();
                var rr=new ReviewV2ProofRootRow{Id=root.Id,ChallengeHash=hash,EnrollmentId=row.EnrollmentId,Generation=row.Generation,CandidateSessionHash=candidateSession.LocalSessionDigest,SourceDigest=state.SourceDigest,ValidUntil=until};
                rr.Ciphertext=keys.Proof.Seal(RootEnvelopeBinding(rr),root);db.Add(rr);row.Attempts=3;return new(null);
            }
            if(row.Attempts!=3||roots.Length!=1||roots[0].Withdrawn||roots[0].ValidUntil<=now)throw new InvalidOperationException();
            var rootRow=roots[0];var candidateRow=await db.Set<ReviewV2SessionRow>().FromSqlInterpolated($"SELECT * FROM \"ReviewV2Sessions\" WHERE \"SessionHash\"={rootRow.CandidateSessionHash} FOR UPDATE").SingleAsync(token);
            var candidatePin=SessionPin(candidateRow);var rootFact=keys.Proof.Open<ReviewV2MfaRoot>(RootEnvelopeBinding(rootRow),rootRow.Ciphertext);
            if(!ReviewV2LifecycleFacts.LiveSession(candidatePin,now)||rootFact.CandidateSessionDigest!=ReviewV2LifecycleFacts.SessionDigest(candidatePin))throw new InvalidOperationException();
            var steps=await db.Set<ReviewV2ProofStepRow>().Where(x=>x.RootId==rootRow.Id).ToArrayAsync(token);
            if(steps.Length!=0&&!replace||steps.Length>=20)throw new InvalidOperationException();
            foreach(var step in steps){if(await db.Set<ReviewV2ConsumptionRow>().AnyAsync(x=>x.ReferenceDigest==step.ReferenceDigest,token))throw new InvalidOperationException();step.Withdrawn=true;}
            var live=db.Set<ReviewV2ProofStepRow>().Where(x=>!x.Withdrawn&&x.ValidUntil>now);
            if(await live.CountAsync(token)>=100||await live.CountAsync(x=>x.OperatorSessionHash==state.OperatorSessionHash,token)>=20)throw new InvalidOperationException();
            var reference=BrokerHandle();if(!ReviewV2AttestationReference.TryParse(reference,out var handleRef))throw new InvalidOperationException();
            var deadline=new[]{now.AddSeconds(120),rootFact.ValidUntil,context.Session.ValidUntil,context.Source.ValidUntil,row.ValidUntil}.Min();
            if(!ReviewV2LifecycleFacts.TryDeriveMfa(rootFact,context.Source,context.Session,state.Binding,handleRef,now,deadline,out var derived))throw new InvalidOperationException();
            var query=new ReviewV2AttestationQuery(handleRef,state.Binding,now,context.Enrollment.ReauthenticateAfter);
            var issuedBody=System.Text.Json.Nodes.JsonNode.Parse(state.CommandJson)!.AsObject();issuedBody["mfaAttestationRef"]=reference;
            var issuedCommand=BrokerCommand(issuedBody.ToJsonString(),row.EnrollmentId);
            var evaluation=lifecycleV2.Evaluate(new(context.Enrollment,context.Target,context.Source,context.Containment,context.Review,context.Decisions),issuedCommand,context.Participant,
                context.Session,state.Binding,query,null,derived,rootFact,context.Proposer,context.Reviewer,now);
            if(!evaluation.Allowed)throw new InvalidOperationException();
            var saved=new ReviewV2ProofStepRow{ReferenceDigest=ReviewV2LifecycleFacts.ReferenceDigest(handleRef)!,EnrollmentId=row.EnrollmentId,Generation=row.Generation,Kind=1,RootId=rootRow.Id,
                OperatorSessionHash=state.OperatorSessionHash,SourceDigest=state.SourceDigest,ValidUntil=deadline};saved.Ciphertext=keys.Proof.Seal(StepEnvelopeBinding(saved),derived!);db.Add(saved);
            return new(null,reference);
        },ct);
    }
    private async Task<ReviewV2BrokerResult> WithdrawCandidate(PlatformDbContext db,ReviewV2BrokerState state,string hash,CancellationToken ct)
    {
        // Consent withdrawal is deny-only and independent of the operator's later grant,
        // source expiry or committed operation. It cannot restore or delete consumed history.
        if(await Scope(db,true,ct) is null)throw new InvalidOperationException();
        var initial=await db.Set<ReviewEnrollmentRow>().AsNoTracking().SingleAsync(x=>x.Id==state.Binding.EnrollmentId&&x.ScopeId==scopeId,ct);
        var target=ReviewSnapshotCodec.Read<ReviewerEnrollment>(initial.Payload);
        var actors=new[]{state.Operator.Actor,target.Actor,target.ProposedBy}.Concat(target.IndependentReview is {} review?[review.Actor]:Array.Empty<IdentityKey>());
        _=await Authorities(db,actors,null,ct);
        _=await db.Set<ReviewV2SubjectFenceRow>().FromSqlInterpolated($"SELECT * FROM \"ReviewV2SubjectFences\" WHERE \"Issuer\"={target.Actor.Issuer} AND \"Subject\"={target.Actor.Subject} FOR SHARE").SingleAsync(ct);
        _=await db.Set<ReviewV2ContainmentRow>().FromSqlInterpolated($"SELECT * FROM \"ReviewV2Containments\" WHERE \"EnrollmentId\"={target.Id} FOR SHARE").SingleAsync(ct);
        var current=await db.Set<ReviewEnrollmentRow>().FromSqlInterpolated($"SELECT * FROM \"ReviewEnrollments\" WHERE \"Id\"={target.Id} FOR SHARE").SingleAsync(ct);
        var enrolled=ReviewSnapshotCodec.Read<ReviewerEnrollment>(current.Payload);
        if(enrolled.Actor!=target.Actor||enrolled.ProposedBy!=target.ProposedBy||enrolled.IndependentReview?.Actor!=target.IndependentReview?.Actor||enrolled.Actor!=state.Binding.Target)throw new InvalidOperationException();
        var sessions=await db.Set<ReviewV2SessionRow>().FromSqlInterpolated($"SELECT * FROM \"ReviewV2Sessions\" WHERE \"EnrollmentId\"={target.Id} AND \"Generation\"={state.Binding.Generation} ORDER BY \"SessionHash\" COLLATE \"C\" FOR UPDATE").ToArrayAsync(ct);
        _=await db.Set<ReviewV2LifecycleSourceRow>().FromSqlInterpolated($"SELECT * FROM \"ReviewV2LifecycleSources\" WHERE \"EnrollmentId\"={target.Id} FOR SHARE").SingleAsync(ct);
        var challenge=await db.Set<ReviewV2ChallengeRow>().FromSqlInterpolated($"SELECT * FROM \"ReviewV2Challenges\" WHERE \"ChallengeHash\"={hash} FOR UPDATE").SingleAsync(ct);
        if(challenge.EnrollmentId!=target.Id||challenge.Generation!=state.Binding.Generation||challenge.BindingDigest!=state.Binding.CommandDigest)throw new InvalidOperationException();
        var roots=await db.Set<ReviewV2ProofRootRow>().FromSqlInterpolated($"SELECT * FROM \"ReviewV2ProofRoots\" WHERE \"ChallengeHash\"={hash} ORDER BY \"Id\" FOR UPDATE").ToArrayAsync(ct);
        foreach(var root in roots){
            var session=sessions.Single(x=>x.SessionHash==root.CandidateSessionHash);var pin=SessionPin(session);
            if(pin.Purpose!=ReviewV2Purpose.CandidateAttestation||pin.Actor!=state.Binding.Target)throw new InvalidOperationException();
            root.Withdrawn=true;if(!session.Revoked){session.Revoked=true;session.Epoch++;}
            var steps=await db.Set<ReviewV2ProofStepRow>().FromSqlInterpolated($"SELECT * FROM \"ReviewV2ProofSteps\" WHERE \"RootId\"={root.Id} ORDER BY \"ReferenceDigest\" COLLATE \"C\" FOR UPDATE").ToArrayAsync(ct);
            foreach(var step in steps)if(!await db.Set<ReviewV2ConsumptionRow>().AnyAsync(x=>x.ReferenceDigest==step.ReferenceDigest,ct))step.Withdrawn=true;
        }
        challenge.Withdrawn=true;return new(null);
    }
}
