using System.Text;
using System.Text.Json;
using Merchora.Application;
using Merchora.Application.ReviewV2;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Merchora.Infrastructure;

public sealed record ReviewV2WebResult(ReviewPersistenceError? Error,JsonElement? Value=null)
{ public override string ToString()=>nameof(ReviewV2WebResult); }
public sealed partial class PostgresReviewStore
{
    private static JsonElement WebJson(object value)=>JsonSerializer.SerializeToElement(value);
    private static string WebText(JsonElement body,string name)=>body.TryGetProperty(name,out var value)&&value.ValueKind==JsonValueKind.String?value.GetString()!:throw new ArgumentException();
    public async Task<string?> WebBearerAsync(string cookie,ReviewV2PrivateCodec key,CancellationToken ct)
    {
        if(role!=ReviewStorageRole.SecurityWebV2||!ReviewV2AttestationReference.TryParse(cookie,out _))return null;
        await using var db=Context();var hash=BrokerHash(cookie);var row=await db.Set<ReviewV2SessionRow>().AsNoTracking().SingleOrDefaultAsync(x=>x.SessionHash==hash,ct);
        if(row is null||!ReviewV2LifecycleFacts.LiveSession(SessionPin(row),Now()))return null;
        var secret=await db.Set<ReviewV2SessionSecretRow>().AsNoTracking().SingleOrDefaultAsync(x=>x.SessionHash==hash,ct);
        return secret is null?null:WebText(key.Open<JsonElement>("security-web/session/"+hash,secret.Ciphertext),"accessToken");
    }
    private async Task<ReviewV2SessionPin> WebCurrent(PlatformDbContext db,string hash,ReviewV2CallerFacts caller,CancellationToken ct)
    {
        if(!WebCaller(caller)||await Scope(db,true,ct) is null)throw new UnauthorizedAccessException();
        var authority=await Authority(db,caller.Actor,true,false,ct)??throw new UnauthorizedAccessException();
        var row=await db.Set<ReviewV2SessionRow>().FromSqlInterpolated($"SELECT * FROM \"ReviewV2Sessions\" WHERE \"SessionHash\"={hash} FOR UPDATE").SingleAsync(ct);
        var pin=SessionPin(row);var now=Now();var participant=new ReviewParticipant(new(caller.Actor,caller.Audience,caller.Client,caller.Assurance,caller.AuthenticatedAt,caller.IssuedAt,caller.ExpiresAt,true,true,VerificationPermission.None),caller.Roles.Capabilities,authority);
        if(pin.Actor!=caller.Actor||pin.Purpose!=ReviewV2Purpose.SecurityManagement||pin.Client!=caller.Client||pin.ProviderSessionDigest!=caller.SessionDigest||
            row.EnrollmentId!=authority.EnrollmentId||row.Generation!=authority.Generation||!ReviewV2LifecycleFacts.LiveSession(pin,now)||
            !new[]{ReviewCapability.ManageEnrollment,ReviewCapability.ApproveEnrollment,ReviewCapability.SuspendAuthority}.Any(cap=>trust.Acting(participant,scopeId,cap,now)))throw new UnauthorizedAccessException();
        return pin;
    }
    private static ReviewV2LifecycleCommand WebCommand(JsonElement data)
    {
        if(data.ValueKind!=JsonValueKind.Object||data.EnumerateObject().Any(x=>x.Name is not ("command" or "confirmation" or "state" or "challenge" or "receipt" or "notice"))||
            WebText(data,"state") is not ("Prepared" or "ProofPending" or "Ready" or "Sending" or "Unknown" or "Conflict" or "Complete" or "Cancelled")||
            data.TryGetProperty("notice",out var notice)&&(notice.ValueKind!=JsonValueKind.String||notice.GetString()!="ReceiptNotVisible")||
            data.TryGetProperty("challenge",out var challenge)&&!ReviewV2AttestationReference.TryParse(challenge.GetString(),out _))throw new ArgumentException();
        var c=data.GetProperty("command");var confirmation=data.GetProperty("confirmation");
        if(!ReviewV2Syntax.Id(WebText(confirmation,"enrollmentId"),out var id)||!ReviewV2Wire.TryRoute("POST",$"/api/admin/v2/reviewer-enrollments/{id:D}/transitions",out var route)||
            ReviewV2Wire.ParseRequest(route!,"application/json",Encoding.UTF8.GetBytes(c.GetRawText()),out var parsed) is not null||parsed is not ReviewV2LifecycleCommand command||command.Action==ReviewerLifecycleAction.BindIdentity||command.ReasonCode!="fixture_lifecycle")throw new ArgumentException();
        if(!ReviewV2Wire.TryRoute("GET",$"/api/admin/v2/reviewer-enrollments/{id:D}/confirmation-context",out var cr)||
            !ReviewV2Wire.ValidateSuccess(cr!,Encoding.UTF8.GetBytes(confirmation.GetRawText()))||WebText(confirmation,"generation")!=command.Generation.ToString(System.Globalization.CultureInfo.InvariantCulture)||
            WebText(confirmation,"revision")!=command.ExpectedRevision.ToString(System.Globalization.CultureInfo.InvariantCulture)||WebText(confirmation,"authorityBindingDigest")!=command.AuthorityBindingDigest)throw new ArgumentException();
        return command;
    }
    private static string WebBinding(JsonElement data,ReviewV2CallerFacts caller)
    {
        if(!ReviewV2Canonical.TryCommand(WebCommand(data),caller.Actor,out var digest))throw new ArgumentException();
        return BrokerHash("security-web/intent/1/"+digest+"/"+data.GetProperty("confirmation").GetRawText());
    }
    private bool WebCaller(ReviewV2CallerFacts caller)=>caller.Purpose==ReviewV2Purpose.SecurityManagement&&
        ReviewV2Wire.TryRoute("GET",$"/api/admin/v2/reviewer-enrollments/{scopeId:D}/transition-context",out var route)&&ReviewV2PortChecks.AuthorityQuery(new(route!,caller,Now(),null));
    public async Task<ReviewV2WebResult> WebCallAsync(string action,JsonElement body,ReviewV2PrivateCodec key,ReviewV2CallerFacts? caller,string? bearer,CancellationToken ct)
    {
        if(role!=ReviewStorageRole.SecurityWebV2)return new(ReviewPersistenceError.Denied);
        using var deadline=CancellationTokenSource.CreateLinkedTokenSource(ct);deadline.CancelAfter(TimeSpan.FromSeconds(10));ct=deadline.Token;
        try{
            var cookie=WebText(body,"cookie");if(!ReviewV2AttestationReference.TryParse(cookie,out _))return new(ReviewPersistenceError.Invalid);var hash=BrokerHash(cookie);
            await using var db=Context();await db.Database.OpenConnectionAsync(ct);await ReviewPersistencePrivileges.ValidateAsync((NpgsqlConnection)db.Database.GetDbConnection(),schema,role,ct);
            await using var tx=await db.Database.BeginTransactionAsync(ct);await db.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout='2s'; SET LOCAL statement_timeout='5s'",ct);
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({"security-web/"+schema},0))",ct);
            var now=Now();JsonElement? response=null;
            if(action=="login-create"){
                if(await db.Set<ReviewV2SecurityWebRow>().CountAsync(x=>x.Kind==0&&x.ValidUntil>now,ct)>=100)throw new InvalidOperationException();
                var data=body.GetProperty("data");if(data.GetRawText().Length>4096)throw new ArgumentException();
                db.Add(new ReviewV2SecurityWebRow{Hash=hash,Kind=0,ValidUntil=now.AddSeconds(120),Ciphertext=key.Seal("security-web/login/"+hash,data)});
            }else if(action=="login-take"){
                var row=await db.Set<ReviewV2SecurityWebRow>().FromSqlInterpolated($"SELECT * FROM \"ReviewV2SecurityWebRecords\" WHERE \"Hash\"={hash} FOR UPDATE").SingleAsync(ct);
                if(row.Kind!=0||row.Version!=0||row.ValidUntil<=now)throw new UnauthorizedAccessException();
                response=key.Open<JsonElement>("security-web/login/"+hash,row.Ciphertext);row.Version++;row.Ciphertext=key.Seal("security-web/login/"+hash,new{used=true});
            }else if(action=="session-create"){
                if(caller is null||!WebCaller(caller)||bearer is null||await Scope(db,true,ct) is null)throw new UnauthorizedAccessException();
                var authority=await Authority(db,caller.Actor,true,false,ct)??throw new UnauthorizedAccessException();
                var participant=new ReviewParticipant(new(caller.Actor,caller.Audience,caller.Client,caller.Assurance,caller.AuthenticatedAt,caller.IssuedAt,caller.ExpiresAt,true,true,VerificationPermission.None),caller.Roles.Capabilities,authority);
                if(!new[]{ReviewCapability.ManageEnrollment,ReviewCapability.ApproveEnrollment,ReviewCapability.SuspendAuthority}.Any(cap=>trust.Acting(participant,scopeId,cap,Now())))throw new UnauthorizedAccessException();
                if(await db.Set<ReviewV2SessionRow>().CountAsync(x=>x.EnrollmentId==authority.EnrollmentId&&!x.Revoked&&x.ValidUntil>now,ct)>=20)throw new InvalidOperationException();
                var until=new[]{caller.ExpiresAt,caller.AuthenticatedAt.AddMinutes(5),authority.ValidUntil,authority.CoverageValidUntil}.Min();
                var pin=new ReviewV2SessionPin(ReviewV2SessionPin.Version,caller.Actor,ReviewV2Purpose.SecurityManagement,caller.Client,caller.SessionDigest,hash,1,caller.IssuedAt,until,false);
                if(!ReviewV2LifecycleFacts.LiveSession(pin,Now()))throw new UnauthorizedAccessException();
                var data=WebJson(new{accessToken=bearer,localHash=hash,expires=until.ToUnixTimeMilliseconds()});
                db.Add(new ReviewV2SessionRow{SessionHash=hash,EnrollmentId=authority.EnrollmentId,Generation=authority.Generation,Epoch=1,ValidUntil=until,PinPayload=ReviewSnapshotCodec.Write(pin)});
                db.Add(new ReviewV2SessionSecretRow{SessionHash=hash,Ciphertext=key.Seal("security-web/session/"+hash,data)});response=data;
            }else if(action=="session-revoke"){
                // Possession of the service-held opaque cookie permits only its own local denial,
                // even after assurance expiry/self-removal. No token or intent is disclosed.
                var initial=await db.Set<ReviewV2SessionRow>().AsNoTracking().SingleOrDefaultAsync(x=>x.SessionHash==hash,ct);
                if(initial is not null){var pin=SessionPin(initial);_ = await Scope(db,true,ct);_ = await Authority(db,pin.Actor,true,false,ct);
                    var row=await db.Set<ReviewV2SessionRow>().FromSqlInterpolated($"SELECT * FROM \"ReviewV2Sessions\" WHERE \"SessionHash\"={hash} FOR UPDATE").SingleAsync(ct);
                    if(!await db.Set<ReviewV2SessionSecretRow>().AnyAsync(x=>x.SessionHash==hash,ct))throw new UnauthorizedAccessException();
                    if(!row.Revoked){row.Revoked=true;row.Epoch++;}}
            }else{
                if(caller is null)throw new UnauthorizedAccessException();var pin=await WebCurrent(db,hash,caller,ct);
                if(action=="session-load"){
                    var secret=await db.Set<ReviewV2SessionSecretRow>().AsNoTracking().SingleAsync(x=>x.SessionHash==hash,ct);response=key.Open<JsonElement>("security-web/session/"+hash,secret.Ciphertext);
                }else{
                    var handle=WebText(body,"id");if(!ReviewV2AttestationReference.TryParse(handle,out _))throw new ArgumentException();var id=BrokerHash(handle);
                    if(action=="intent-create"){
                        var data=body.GetProperty("data");var command=WebCommand(data);
                        if(WebText(data,"state")!="Prepared"||data.TryGetProperty("challenge",out _)||data.TryGetProperty("receipt",out _))throw new ArgumentException();
                        if(!await db.Set<ReviewEnrollmentRow>().AnyAsync(x=>x.Id==command.Route.EnrollmentId&&x.ScopeId==scopeId&&x.Generation==command.Generation,ct)||
                            await db.Set<ReviewV2SecurityWebRow>().CountAsync(x=>x.Kind==1&&x.SessionHash==hash&&x.ValidUntil>Now(),ct)>=20||
                            await db.Set<ReviewV2SecurityWebRow>().CountAsync(x=>x.Kind==1&&x.ValidUntil>Now(),ct)>=100)throw new UnauthorizedAccessException();
                        db.Add(new ReviewV2SecurityWebRow{Hash=id,Kind=1,SessionHash=hash,OperationId=command.OperationId,EnrollmentId=command.Route.EnrollmentId,BindingDigest=WebBinding(data,caller),
                            ValidUntil=pin.ValidUntil,Ciphertext=key.Seal("security-web/intent/"+id,data)});response=WebJson(new{version="0",data});
                    }else{
                        var row=await db.Set<ReviewV2SecurityWebRow>().FromSqlInterpolated($"SELECT * FROM \"ReviewV2SecurityWebRecords\" WHERE \"Hash\"={id} FOR UPDATE").SingleAsync(ct);
                        if(row.Kind!=1||row.SessionHash!=hash||row.ValidUntil<=Now())throw new UnauthorizedAccessException();
                        var data=key.Open<JsonElement>("security-web/intent/"+id,row.Ciphertext);
                        if(action=="intent-put"){
                            if(!long.TryParse(WebText(body,"version"),out var version)||version!=row.Version)throw new InvalidOperationException();
                            var next=body.GetProperty("data");var command=WebCommand(next);
                            if(command.OperationId!=row.OperationId||command.Route.EnrollmentId!=row.EnrollmentId||WebBinding(next,caller)!=row.BindingDigest)throw new UnauthorizedAccessException();
                            var oldState=WebText(data,"state");var nextState=WebText(next,"state");
                            if(oldState is "Complete" or "Cancelled"&&nextState!=oldState||nextState=="Sending"&&command.Action is ReviewerLifecycleAction.ValidateMfa or ReviewerLifecycleAction.Review or ReviewerLifecycleAction.Activate&&oldState is not ("Ready" or "Sending" or "Unknown" or "Conflict"))throw new InvalidOperationException();
                            if(nextState=="Complete"){
                                var op=await db.Set<ReviewOperationRow>().AsNoTracking().SingleOrDefaultAsync(x=>x.OperationId==row.OperationId&&x.Kind==3&&x.TargetId==row.EnrollmentId&&x.Issuer==caller.Actor.Issuer&&x.Subject==caller.Actor.Subject,ct);
                                var receipt=next.GetProperty("receipt");var original=receipt.GetProperty("receipt");
                                var posted=receipt.TryGetProperty("replayed",out _);
                                if(op is null||!ReviewV2Canonical.TryCommand(command,caller.Actor,out var digest)||op.BindingDigest!=digest||
                                    !ReviewV2Wire.TryRoute(posted?"POST":"GET",$"/api/admin/v2/reviewer-enrollments/{row.EnrollmentId:D}/"+(posted?"transitions":$"operations/{row.OperationId:D}"),out var route)||
                                    !ReviewV2Wire.ValidateSuccess(route!,Encoding.UTF8.GetBytes(receipt.GetRawText()),posted?command:null)||WebText(original,"operationId")!=op.OperationId.ToString("D")||WebText(original,"eventId")!=op.EventId.ToString("D")||
                                    WebText(original,"recordedAt")!=op.RecordedAt.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss.ffffff'Z'",System.Globalization.CultureInfo.InvariantCulture)||
                                    WebText(original,"generation")!=command.Generation.ToString(System.Globalization.CultureInfo.InvariantCulture)||WebText(original,"revision")!=op.Revision.ToString(System.Globalization.CultureInfo.InvariantCulture))throw new InvalidOperationException();
                            }else if(next.TryGetProperty("receipt",out _))throw new ArgumentException();
                            row.Version++;row.Ciphertext=key.Seal("security-web/intent/"+id,next);data=next;
                        }else if(action!="intent-get")throw new ArgumentException();
                        response=WebJson(new{version=row.Version.ToString(System.Globalization.CultureInfo.InvariantCulture),data});
                    }
                }
            }
            await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return new(null,response);
        }catch(UnauthorizedAccessException){return new(ReviewPersistenceError.Denied);}
        catch(Exception e)when(e is NpgsqlException or DbUpdateException or OperationCanceledException){return new(ReviewPersistenceError.Unavailable);}
        catch(Exception e)when(e is InvalidOperationException or ArgumentException or System.Text.Json.JsonException){return new(ReviewPersistenceError.Conflict);}
        catch(System.Security.Cryptography.CryptographicException){return new(ReviewPersistenceError.Unavailable);}
    }
}
