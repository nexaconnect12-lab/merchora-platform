using Merchora.Application;
using Microsoft.AspNetCore.Mvc;

namespace Merchora.Api;

internal static class SourceDocumentEndpoints
{
    public static void MapDocuments(this RouteGroupBuilder drafts)
    {
        var group = drafts.MapGroup("/{id:guid}/sourcing/documents");
        group.MapGet("",async (Guid tenantId, Guid storeId, Guid id, HttpContext context,
            ISourceDocuments files, CancellationToken ct) =>
        {
            if (!IdentityClaims.TryRead(context.User,out var actor)) return Results.Forbid();
            var result = await files.Documents(actor,tenantId,storeId,id,ct);
            return result == null ? Results.NotFound() : Results.Ok(result);
        });
        group.MapPost("/archive",async (Guid tenantId, Guid storeId, Guid id, HttpContext context,
            SetArchive input, ISourceDocuments files, CancellationToken ct) =>
        {
            if (!IdentityClaims.TryRead(context.User,out var actor)) return Results.Forbid();
            if (input.Id == Guid.Empty || input.Scope?.Valid() != true || input.Revision <= 0) return Results.BadRequest();
            var result = await files.ArchiveDocument(actor,tenantId,storeId,id,input,ct);
            return result == OriginalResult.Saved ? Results.Ok(new {saved=true}) : Response(result);
        }).WithMetadata(new RequestSizeLimitAttribute(1024));
        group.MapMethods("/{document:guid}",["GET","PUT"],Transfer)
            .WithMetadata(new RequestSizeLimitAttribute(OriginalLimits.Bytes));
    }

    private static IResult Response(OriginalResult result) => result switch
    {
        OriginalResult.Saved => Results.NoContent(),
        OriginalResult.Missing => Results.NotFound(),
        OriginalResult.Conflict => Results.Conflict(),
        OriginalResult.Invalid => Results.BadRequest(),
        _ => Results.StatusCode(503)
    };

    private static async Task<IResult> Transfer(Guid tenantId, Guid storeId, Guid id, Guid document,
        HttpContext context, ISourceDocuments files, IStoreAuthorization authorization, CancellationToken ct)
    {
        if (!IdentityClaims.TryRead(context.User,out var actor)) return Results.Forbid();
        if (!await authorization.AllowsAsync(actor,tenantId,storeId,StorePermission.EditProducts,ct)) return Results.NotFound();
        var request = context.Request;
        try
        {
            if (HttpMethods.IsGet(request.Method))
            {
                var result = await files.DownloadDocument(actor,tenantId,storeId,id,document,ct);
                if (result.File is not {} file) return Response(result.Status);
                var ext = file.Type switch { "image/png"=>"png","image/webp"=>"webp","image/jpeg"=>"jpg",_=>"pdf" };
                context.Response.Headers.XContentTypeOptions="nosniff";
                context.Response.Headers.ContentSecurityPolicy="sandbox; default-src 'none'";
                return Results.File(file.Bytes,file.Type,"evidence."+ext);
            }
            if (request.ContentLength is not long length || length < 12) return Results.BadRequest();
            if (length > OriginalLimits.Bytes) return Results.StatusCode(413);
            if (request.ContentType is not ("image/jpeg" or "image/png" or "image/webp" or "application/pdf"))
                return Results.StatusCode(415);
            var h = request.Headers;
            if (!Guid.TryParseExact(h["X-Shop-Id"],"D",out var shop) ||
                !int.TryParse(h["X-Shop-Revision"],out var sr) || !int.TryParse(h["X-Source-Revision"],out var link) ||
                !int.TryParse(h["X-Draft-Revision"],out var dr)) return Results.BadRequest();
            var bytes = new byte[length];
            await request.Body.ReadExactlyAsync(bytes,ct);
            return Response(await files.UploadDocument(actor,tenantId,storeId,id,new(shop,dr,link,sr),document,
                h["X-Document-Kind"].ToString(),request.ContentType,bytes,ct));
        }
        catch (Exception e) when (e is Amazon.Runtime.AmazonClientException or Amazon.Runtime.AmazonServiceException
            or IOException or HttpRequestException or OperationCanceledException)
        {
            return Results.StatusCode(503);
        }
    }
}
