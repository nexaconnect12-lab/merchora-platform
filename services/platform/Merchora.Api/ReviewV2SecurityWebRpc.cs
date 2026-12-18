using System.Text.Json;
using Merchora.Application.ReviewV2;
using Merchora.Infrastructure;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http.Features;

namespace Merchora.Api;

public sealed record ReviewV2SecurityWebService(PostgresReviewStore Store,ReviewV2PrivateCodec Key)
{public override string ToString()=>nameof(ReviewV2SecurityWebService);}
public static class ReviewV2SecurityWebRpc
{
    public static async Task<bool> Handle(HttpContext http)
    {
        if(!http.Request.Path.StartsWithSegments("/private/security-web"))return false;
        http.Response.Headers.CacheControl="no-store";var service=http.RequestServices.GetService<ReviewV2SecurityWebService>();
        var settings=http.RequestServices.GetRequiredService<ReviewV2SecuritySettings>();
        async Task Fail(int status,string code){await ReviewV2Host.Error(status,code).ExecuteAsync(http);}
        if(service is null||(http.Features.Get<IHttpRequestFeature>()?.RawTarget??"")!="/private/security-web"||http.Request.Method!="POST"){await Fail(404,"resource_unavailable");return true;}
        if(!http.Request.IsHttps||!settings.ServiceCertificate(await http.Connection.GetClientCertificateAsync(http.RequestAborted),DateTimeOffset.UtcNow)){await Fail(401,"invalid_authentication");return true;}
        try{
            if(http.Request.ContentLength>16384||http.Request.ContentType?.Split(';')[0]!="application/json"){await Fail(400,"invalid_request");return true;}
            using var buffer=new MemoryStream();var bytes=new byte[2048];for(;;){var count=await http.Request.Body.ReadAsync(bytes,http.RequestAborted);if(count==0)break;if(buffer.Length+count>16384){await Fail(413,"request_too_large");return true;}await buffer.WriteAsync(bytes.AsMemory(0,count),http.RequestAborted);}
            var bodyBytes=buffer.ToArray();if(!ReviewV2Authentication.Unambiguous(bodyBytes)){await Fail(400,"invalid_request");return true;}
            using var doc=JsonDocument.Parse(bodyBytes);var body=doc.RootElement;var action=body.GetProperty("action").GetString();
            var fields=action switch{
                "login-create"=>new[]{"action","cookie","data"},"login-take" or "session-create" or "session-load" or "session-revoke"=>["action","cookie"],
                "intent-create"=>["action","cookie","id","data"],"intent-get"=>["action","cookie","id"],"intent-put"=>["action","cookie","id","data","version"],_=>Array.Empty<string>()};
            if(fields.Length==0||body.EnumerateObject().Count()!=fields.Length||body.EnumerateObject().Any(x=>!fields.Contains(x.Name,StringComparer.Ordinal))){await Fail(400,"invalid_request");return true;}
            var cookie=body.GetProperty("cookie").GetString()!;ReviewV2CallerFacts? caller=null;string? token=null;
            if(action is not ("login-create" or "login-take" or "session-revoke")){
                if(action=="session-create")token=http.Request.Headers.Authorization.ToString() is {} header&&header.StartsWith("Bearer ",StringComparison.Ordinal)?header[7..]:null;
                else{if(http.Request.Headers.Authorization.Count!=0){await Fail(400,"invalid_request");return true;}token=await service.Store.WebBearerAsync(cookie,service.Key,http.RequestAborted);http.Request.Headers.Authorization="Bearer "+token;}
                if(token is null||!(await http.AuthenticateAsync(ReviewV2SecuritySettings.Profile.Scheme)).Succeeded||http.Items[typeof(ReviewV2CallerFacts)] is not ReviewV2CallerFacts verified){await Fail(403,"access_denied");return true;}caller=verified;
            }
            var result=await service.Store.WebCallAsync(action!,body,service.Key,caller,token,http.RequestAborted);
            if(result.Error is {} error)await Fail(error==ReviewPersistenceError.Denied?403:error==ReviewPersistenceError.Unavailable?503:409,error==ReviewPersistenceError.Denied?"access_denied":error==ReviewPersistenceError.Unavailable?"operation_unavailable":"binding_conflict");
            else await Results.Json(new{value=result.Value}).ExecuteAsync(http);
        }catch(Exception e)when(e is JsonException or ArgumentException or InvalidOperationException or KeyNotFoundException){await Fail(400,"invalid_request");}
        catch{await Fail(503,"operation_unavailable");}
        return true;
    }
}
