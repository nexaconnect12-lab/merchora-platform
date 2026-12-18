using System.Net;
using System.Security.Authentication;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Merchora.Application;
using Merchora.Application.ReviewV2;
using Merchora.Infrastructure;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Server.Kestrel.Https;
using Microsoft.AspNetCore.WebUtilities;
using Npgsql;

namespace Merchora.Api;

public static class ReviewV2CandidateHost
{
    public const string Cookie="__Host-merchora-review-candidate-v2";
    public static async Task RunAsync(WebApplicationBuilder builder,ReviewV2CandidateSettings settings)
    {
        builder.Logging.ClearProviders();var privateSettings=settings.Private;var publicPort=new Uri(settings.Origin).Port;
        using var certificate=privateSettings.LoadServerCertificate();
        builder.WebHost.ConfigureKestrel(server=>{
            server.Listen(IPAddress.Loopback,privateSettings.Port,endpoint=>endpoint.UseHttps(certificate,https=>{
                https.SslProtocols=SslProtocols.Tls12|SslProtocols.Tls13;https.ClientCertificateMode=ClientCertificateMode.RequireCertificate;
                https.ClientCertificateValidation=(cert,_,_)=>privateSettings.ServiceCertificate(cert,DateTimeOffset.UtcNow);
            }));
            server.Listen(IPAddress.Loopback,publicPort,endpoint=>endpoint.UseHttps(certificate,https=>https.SslProtocols=SslProtocols.Tls12|SslProtocols.Tls13));
        });
        await using(var connection=new NpgsqlConnection(settings.Connection)){await connection.OpenAsync();await ReviewPersistencePrivileges.ValidateAsync(connection,"review_it_"+privateSettings.FixtureId,ReviewStorageRole.BrokerAcquisitionV2);}
        builder.Services.AddSingleton(settings);builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddSingleton(new PostgresReviewStore(settings.Connection,ReviewStorageRole.BrokerAcquisitionV2,privateSettings.ScopeId,
            new(privateSettings.Issuer,privateSettings.PublicIssuer,ReviewV2SecuritySettings.Profile.Audience,ReviewV2SecuritySettings.Profile.Client),TimeSpan.FromMinutes(20),TimeProvider.System));
        builder.Services.AddSingleton(new ReviewV2CandidateKeys(new(Convert.FromHexString(settings.StateKey),"session"),new(Convert.FromHexString(settings.ProofKey),"proof")));builder.Services.AddSingleton<ReviewV2CandidateOidc>();
        builder.Services.AddAuthentication(ReviewV2SecuritySettings.Profile.Scheme).AddJwtBearer(ReviewV2SecuritySettings.Profile.Scheme,options=>{
            ReviewV2Authentication.ConfigureSecurity(options,privateSettings);options.BackchannelHttpHandler=ReviewV2CandidateOidc.ScopedHandler(privateSettings.Issuer,settings.Ca,true);
        });builder.Services.AddAuthorization();
        var app=builder.Build();app.UseRouting();
        app.Use(async(http,next)=>{
            http.Response.Headers.CacheControl="no-store";http.Response.Headers["Referrer-Policy"]="no-referrer";
            http.Response.Headers.ContentSecurityPolicy="default-src 'none'; form-action 'self' "+new Uri(privateSettings.Issuer).GetLeftPart(UriPartial.Authority)+"; frame-ancestors 'none'; base-uri 'none'";
            var browser=http.Connection.LocalPort==publicPort;var raw=http.Features.Get<IHttpRequestFeature>()?.RawTarget??"";
            if(!http.Request.IsHttps||browser&&http.Request.Host.Value!=new Uri(settings.Origin).Authority||raw.Length>8192||raw.Split('?')[0].Contains('%')||
                !CanonicalPath(http,browser)||http.GetEndpoint() is null){await Error(404).ExecuteAsync(http);return;}
            if(!browser&&(!privateSettings.ServiceCertificate(await http.Connection.GetClientCertificateAsync(http.RequestAborted),DateTimeOffset.UtcNow)||
                http.Request.Headers[ReviewV2SecurityHost.SessionHeader].Count!=1||!ReviewV2Syntax.Digest(http.Request.Headers[ReviewV2SecurityHost.SessionHeader][0])||http.Request.QueryString.HasValue)){
                await Error(401).ExecuteAsync(http);return;
            }
            if(browser&&http.Request.Method=="POST"&&(http.Request.Headers.Origin.Count!=1||http.Request.Headers.Origin[0]!=settings.Origin)){await Error(403).ExecuteAsync(http);return;}
            if(browser&&http.Request.Path!="/candidate/callback"&&http.Request.QueryString.HasValue){await Error(400).ExecuteAsync(http);return;}
            try{await next();if(!http.Response.HasStarted&&http.Response.StatusCode is 401 or 403)await Error(http.Response.StatusCode).ExecuteAsync(http);}
            catch{if(http.Response.HasStarted)http.Abort();else await Error(503).ExecuteAsync(http);}
        });
        app.UseAuthentication();app.UseAuthorization();
        app.MapPost("/private/candidate-broker/enrollments/{enrollmentId}/challenges",async(HttpContext http,PostgresReviewStore store,ReviewV2CandidateKeys cipher)=>{
            var idText=http.Request.RouteValues["enrollmentId"]?.ToString();if(!ReviewV2Syntax.Id(idText,out var enrollment))return Error(400);
            var bytes=await Body(http,"application/json");if(bytes is null)return Error(400);
            if(!JsonShape(bytes))return Error(400);
            var result=await store.CreateCandidateChallengeAsync(enrollment,new UTF8Encoding(false,true).GetString(bytes),Caller(http),Local(http),cipher,http.RequestAborted);
            return result.Error is {} error?Failure(error):Results.Json(new{contractVersion="2",challenge=result.Handle});
        }).RequireAuthorization();
        app.MapPost("/private/candidate-broker/challenges/{challenge}/steps",async(HttpContext http,PostgresReviewStore store,ReviewV2CandidateKeys cipher)=>{
            var bytes=await Body(http,"application/json");if(bytes is null||!JsonShape(bytes))return Error(400);
            using var json=JsonDocument.Parse(bytes);if(json.RootElement.ValueKind!=JsonValueKind.Object||json.RootElement.EnumerateObject().Count()!=1||
                !json.RootElement.TryGetProperty("replace",out var replace)||replace.ValueKind is not (JsonValueKind.True or JsonValueKind.False))return Error(400);
            var result=await store.CandidateChallengeAsync(Handle(http),cipher,4,caller:Caller(http),local:Local(http),replace:replace.GetBoolean(),ct:http.RequestAborted);
            return result.Error is {} error?Failure(error):Results.Json(new{contractVersion="2",mfaAttestationRef=result.Handle});
        }).RequireAuthorization();
        app.MapGet("/candidate/challenges/{challenge}",async(HttpContext http,PostgresReviewStore store,ReviewV2CandidateKeys cipher)=>{
            if(http.Request.QueryString.HasValue)return Error(400);var result=await store.CandidateChallengeAsync(Handle(http),cipher,0,ct:http.RequestAborted);
            if(result.Error is {} error)return Failure(error);var state=result.State!;
            // Native same-origin form POSTs need a non-opaque Origin. Callback responses remain no-referrer.
            http.Response.Headers["Referrer-Policy"]="same-origin";
            http.Response.Cookies.Append(Cookie,state.Cookie,new(){Secure=true,HttpOnly=true,SameSite=SameSiteMode.Lax,Path="/",MaxAge=TimeSpan.FromSeconds(120),IsEssential=true});
            var challenge=HtmlEncoder.Default.Encode(Handle(http));var csrf=PostgresReviewStore.BrokerHash("authorize/"+state.Cookie+"/"+Handle(http));
            var cancelCsrf=PostgresReviewStore.BrokerHash("cancel/"+state.Cookie+"/"+Handle(http));
            var action=HtmlEncoder.Default.Encode(state.Binding.Action.ToString());var target=state.Binding.EnrollmentId.ToString("D");
            return Results.Content($"<!doctype html><html lang=\"en\"><meta charset=\"utf-8\"><title>Candidate MFA consent</title><h1>Candidate MFA consent</h1><p>Generated enrollment {target}. Action: {action}. This records a proof only.</p><form method=\"post\" action=\"/candidate/authorize\"><input type=\"hidden\" name=\"challenge\" value=\"{challenge}\"><input type=\"hidden\" name=\"csrf\" value=\"{csrf}\"><label><input type=\"checkbox\" name=\"consent\" value=\"yes\" required>Allow one proof for this enrollment, action and operation {state.Binding.OperationId:D}.</label><button>Continue to MFA</button></form><form method=\"post\" action=\"/candidate/cancel\"><input type=\"hidden\" name=\"challenge\" value=\"{challenge}\"><input type=\"hidden\" name=\"csrf\" value=\"{cancelCsrf}\"><button>Cancel this proof request</button></form></html>","text/html; charset=utf-8");
        });
        app.MapPost("/candidate/authorize",async(HttpContext http,PostgresReviewStore store,ReviewV2CandidateKeys cipher)=>{
            var form=await Form(http,true);if(form is null)return Error(400);var result=await store.CandidateChallengeAsync(form["challenge"],cipher,1,http.Request.Cookies[Cookie],ct:http.RequestAborted);
            if(result.Error is {} error)return Failure(error);var state=result.State!;var issuer=privateSettings.Issuer;var profile=ReviewV2Profile.For(ReviewV2Purpose.CandidateAttestation);
            var url=QueryHelpers.AddQueryString(issuer+"/protocol/openid-connect/auth",new Dictionary<string,string?>{
                ["client_id"]=profile.Client,["redirect_uri"]=settings.Origin+"/candidate/callback",["response_type"]="code",["scope"]="openid",["state"]=form["challenge"],["nonce"]=state.Nonce,
                ["code_challenge"]=Microsoft.IdentityModel.Tokens.Base64UrlEncoder.Encode(System.Security.Cryptography.SHA256.HashData(Encoding.ASCII.GetBytes(state.Verifier))),["code_challenge_method"]="S256",
                ["prompt"]="login",["max_age"]="0",["acr_values"]=VerificationDecisionPolicy.RequiredAssurance});
            return SeeOther(http,url);
        });
        app.MapGet("/candidate/callback",async(HttpContext http,PostgresReviewStore store,ReviewV2CandidateKeys cipher,ReviewV2CandidateOidc oidc)=>{
            var q=http.Request.Query;if(q.Any(x=>!new[]{"state","code","iss","session_state"}.Contains(x.Key,StringComparer.Ordinal)||x.Value.Count!=1)||q["iss"]!=privateSettings.Issuer||
                q["code"].ToString().Length is <1 or >4096||!ReviewV2AttestationReference.TryParse(q["state"],out _))return Error(400);
            var result=await store.CandidateChallengeAsync(q["state"]!,cipher,2,http.Request.Cookies[Cookie],ct:http.RequestAborted);if(result.Error is {} error)return Failure(error);
            var state=result.State!;ReviewV2CandidateAuthentication fact;
            try{fact=await oidc.ExchangeAsync(q["code"]!,state.Verifier,state.Nonce,http.RequestAborted);}
            catch(OperationCanceledException){return Error(503);}
            catch(HttpRequestException dependency)when(dependency.StatusCode is null||(int)dependency.StatusCode>=500){return Error(503);}
            catch{return Error(401);}
            var recorded=await store.CandidateChallengeAsync(q["state"]!,cipher,3,http.Request.Cookies[Cookie],fact,ct:http.RequestAborted);
            return recorded.Error is {} failed?Failure(failed):SeeOther(http,"/candidate/complete");
        });
        app.MapPost("/candidate/cancel",async(HttpContext http,PostgresReviewStore store,ReviewV2CandidateKeys cipher)=>{
            var form=await Form(http,false);if(form is null)return Error(400);var result=await store.CandidateChallengeAsync(form["challenge"],cipher,5,http.Request.Cookies[Cookie],ct:http.RequestAborted);
            if(result.Error is {} error)return Failure(error);http.Response.Cookies.Delete(Cookie,new(){Secure=true,HttpOnly=true,Path="/"});return SeeOther(http,"/candidate/complete");
        });
        app.MapGet("/candidate/complete",()=>Results.Content("<!doctype html><html lang=\"en\"><meta charset=\"utf-8\"><title>Candidate ceremony complete</title><h1>Candidate ceremony complete</h1><p>Return to the operator. No lifecycle action was submitted.</p></html>","text/html; charset=utf-8"));
        await app.RunAsync();
    }
    private static ReviewV2CallerFacts Caller(HttpContext http)=>(ReviewV2CallerFacts)http.Items[typeof(ReviewV2CallerFacts)]!;
    private static string Local(HttpContext http)=>http.Request.Headers[ReviewV2SecurityHost.SessionHeader][0]!;
    private static string Handle(HttpContext http)=>http.Request.RouteValues["challenge"]?.ToString()??"";
    private static bool CanonicalPath(HttpContext http,bool browser)
    {
        var path=http.Request.Path.Value??"";var method=http.Request.Method;
        if(browser)return method=="GET"&&(path is "/candidate/callback" or "/candidate/complete"||
                ReviewV2AttestationReference.TryParse(Handle(http),out _)&&path=="/candidate/challenges/"+Handle(http))||
            method=="POST"&&path is "/candidate/authorize" or "/candidate/cancel";
        if(method!="POST")return false;
        var id=http.Request.RouteValues["enrollmentId"]?.ToString();
        return ReviewV2Syntax.Id(id,out var enrollment)&&path==$"/private/candidate-broker/enrollments/{enrollment:D}/challenges"||
            ReviewV2AttestationReference.TryParse(Handle(http),out _)&&path=="/private/candidate-broker/challenges/"+Handle(http)+"/steps";
    }
    private static IResult Error(int status)=>ReviewV2Host.Error(status,status==401?"invalid_authentication":status==403?"access_denied":status==404?"resource_unavailable":status==409?"binding_conflict":status==503?"operation_unavailable":"invalid_request");
    private static IResult Failure(ReviewPersistenceError error)=>Error(error switch{ReviewPersistenceError.Denied=>403,ReviewPersistenceError.Invalid=>400,ReviewPersistenceError.Conflict or ReviewPersistenceError.OperationConflict=>409,_=>503});
    private static IResult SeeOther(HttpContext http,string url){http.Response.StatusCode=303;http.Response.Headers.Location=url;return Results.Empty;}
    private static bool JsonShape(byte[] bytes){try{return ReviewV2Authentication.Unambiguous(bytes);}catch{return false;}}
    private static async Task<byte[]?> Body(HttpContext http,string type)
    {
        if(http.Request.ContentLength>4096||http.Request.ContentType?.Split(';')[0]!=type)return null;using var body=new MemoryStream();var buffer=new byte[1024];
        for(;;){var count=await http.Request.Body.ReadAsync(buffer,http.RequestAborted);if(count==0)return body.ToArray();if(body.Length+count>4096)return null;await body.WriteAsync(buffer.AsMemory(0,count),http.RequestAborted);}
    }
    private static async Task<Dictionary<string,string>?> Form(HttpContext http,bool consent)
    {
        var body=await Body(http,"application/x-www-form-urlencoded");if(body is null)return null;string text;try{text=new UTF8Encoding(false,true).GetString(body);}catch{return null;}
        var values=QueryHelpers.ParseQuery(text);
        if(values.Count!=(consent?3:2)||values.Any(x=>x.Value.Count!=1||!new[]{"challenge","csrf","consent"}.Contains(x.Key,StringComparer.Ordinal))||
            !values.TryGetValue("challenge",out var challenge)||!ReviewV2AttestationReference.TryParse(challenge,out _)||!values.TryGetValue("csrf",out var csrf)||
            !http.Request.Cookies.TryGetValue(Cookie,out var cookie)||!ReviewV2AttestationReference.TryParse(cookie,out _)||
            csrf!=PostgresReviewStore.BrokerHash((consent?"authorize/":"cancel/")+cookie+"/"+challenge)||consent&&values["consent"]!="yes")return null;
        return values.ToDictionary(x=>x.Key,x=>x.Value.ToString(),StringComparer.Ordinal);
    }
}
