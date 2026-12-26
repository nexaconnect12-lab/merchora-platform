using Merchora.Application;
using Microsoft.AspNetCore.Mvc;

namespace Merchora.Api;

internal static class StudioEndpoints
{
    public static void MapStudio(this WebApplication app)
    {
        var group = app.MapGroup("/api/tenants/{tenantId:guid}/stores/{storeId:guid}/studio/drafts")
            .RequireAuthorization().RequireRateLimiting("api");
        group.AddEndpointFilter(async (context, next) =>
        {
            context.HttpContext.Response.Headers.CacheControl = "no-store";
            return await next(context);
        });
        group.MapDocuments();
        group.MapMerchandising();
        group.MapGet("/{id:guid}/sourcing/availability", async (Guid tenantId, Guid storeId, Guid id,
            HttpContext context, ISourcingAvailability availability, CancellationToken ct) =>
        {
            if (!IdentityClaims.TryRead(context.User,out var actor)) return Results.Forbid();
            var view = await availability.ReadAvailability(actor,tenantId,storeId,id,ct);
            return view == null ? Results.NotFound() : Results.Ok(view);
        });
        group.MapPost("/{id:guid}/sourcing/availability", async (Guid tenantId, Guid storeId, Guid id,
            SaveAvailability input, HttpContext context, ISourcingAvailability availability, CancellationToken ct) =>
        {
            if (!IdentityClaims.TryRead(context.User,out var actor)) return Results.Forbid();
            if (!input.Valid()) return Results.BadRequest();
            var result = await availability.SaveAvailability(actor,tenantId,storeId,id,input,ct);
            return result.Status == SourceResult.Saved ? Results.Ok(result.Configuration) : SourceResponse(result.Status);
        }).WithMetadata(new RequestSizeLimitAttribute(2048));
        group.MapGet("/{id:guid}/sourcing/purchase", async (Guid tenantId, Guid storeId, Guid id,
            HttpContext context, IPurchaseCosts costs, CancellationToken ct) =>
        {
            if (!IdentityClaims.TryRead(context.User,out var actor)) return Results.Forbid();
            var view = await costs.ReadPurchase(actor,tenantId,storeId,id,ct);
            return view == null ? Results.NotFound() : Results.Ok(view);
        });
        group.MapPost("/{id:guid}/sourcing/purchase", async (Guid tenantId, Guid storeId, Guid id, SavePurchase input,
            HttpContext context, IPurchaseCosts costs, CancellationToken ct) =>
        {
            if (!IdentityClaims.TryRead(context.User,out var actor)) return Results.Forbid();
            if (input.Parse() == null) return Results.BadRequest();
            var result = await costs.SavePurchase(actor,tenantId,storeId,id,input,ct);
            return result.Status == SourceResult.Saved ? Results.Ok(result.Purchase) : SourceResponse(result.Status);
        }).WithMetadata(new RequestSizeLimitAttribute(2048));
        static IResult SourceResponse(SourceResult result) => result switch
        {
            SourceResult.Saved => Results.Ok(new { saved = true }),
            SourceResult.Conflict => Results.Conflict(),
            _ => Results.NotFound()
        };
        group.MapGet("/{id:guid}/sourcing", async (Guid tenantId, Guid storeId, Guid id, HttpContext context,
            ISourcing sourcing, CancellationToken ct) =>
        {
            if (!IdentityClaims.TryRead(context.User, out var actor)) return Results.Forbid();
            var view = await sourcing.Sourcing(actor,tenantId,storeId,id,ct);
            return view == null ? Results.NotFound() : Results.Ok(view);
        });
        group.MapPost("/{id:guid}/sourcing/shops", async (Guid tenantId, Guid storeId, Guid id, SaveShop input,
            HttpContext context, ISourcing sourcing, CancellationToken ct) =>
        {
            if (!IdentityClaims.TryRead(context.User, out var actor)) return Results.Forbid();
            if (!input.Valid()) return Results.BadRequest();
            return SourceResponse(await sourcing.SaveShop(actor,tenantId,storeId,id,input,ct));
        }).WithMetadata(new RequestSizeLimitAttribute(4096));
        group.MapPost("/{id:guid}/sourcing", async (Guid tenantId, Guid storeId, Guid id, SaveSource input,
            HttpContext context, ISourcing sourcing, CancellationToken ct) =>
        {
            if (!IdentityClaims.TryRead(context.User, out var actor)) return Results.Forbid();
            if (!input.Valid()) return Results.BadRequest();
            return SourceResponse(await sourcing.SaveSource(actor,tenantId,storeId,id,input,ct));
        }).WithMetadata(new RequestSizeLimitAttribute(8192));
        group.MapGet("/{id:guid}/photo-approvals", async (Guid tenantId, Guid storeId, Guid id, HttpContext context,
            IPhotoVersions versions, CancellationToken ct) =>
        {
            if (!IdentityClaims.TryRead(context.User, out var actor)) return Results.Forbid();
            context.Response.Headers.CacheControl="private, no-store";
            var review=await versions.ReviewPhotos(actor,tenantId,storeId,id,ct);
            return review==null ? Results.NotFound() : Results.Ok(review);
        });
        group.MapPost("/{id:guid}/photo-approvals", async (Guid tenantId, Guid storeId, Guid id, ApprovePhoto input,
            HttpContext context, IPhotoVersions versions, CancellationToken ct) =>
        {
            if (!IdentityClaims.TryRead(context.User, out var actor)) return Results.Forbid();
            if (!input.Valid || id==Guid.Empty) return Results.BadRequest();
            var result=await versions.Approve(actor,tenantId,storeId,id,input,ct);
            return result.Status switch
            {
                OriginalResult.Saved => Results.Ok(result.Approval),
                OriginalResult.Conflict => Results.Conflict(),
                OriginalResult.Missing => Results.NotFound(),
                _ => Results.BadRequest()
            };
        }).WithMetadata(new RequestSizeLimitAttribute(512));
        group.MapGet("/{id:guid}/versions", async (Guid tenantId, Guid storeId, Guid id, HttpContext context,
            IPhotoVersions versions, CancellationToken ct) =>
        {
            if (!IdentityClaims.TryRead(context.User, out var actor)) return Results.Forbid();
            var history = await versions.ListVersions(actor, tenantId, storeId, id, ct);
            return history == null ? Results.NotFound() : Results.Ok(history);
        });
        group.MapGet("/{id:guid}/versions/{number:int:min(1):max(50)}/thumbnail", async (Guid tenantId, Guid storeId, Guid id,
            int number, HttpContext context, IPhotoVersions versions, CancellationToken ct) =>
        {
            if (!IdentityClaims.TryRead(context.User, out var actor)) return Results.Forbid();
            context.Response.Headers.XContentTypeOptions = "nosniff";
            var file = await versions.VersionThumbnail(actor,tenantId,storeId,id,number,ct);
            return file == null ? Results.NotFound() : Results.File(file.Bytes, file.Type);
        }).RequireRateLimiting("studio-images");
        group.MapGet("/{id:guid}/versions/{number:int:min(1):max(50)}", async (Guid tenantId, Guid storeId, Guid id,
            int number, HttpContext context, IPhotoVersions versions, CancellationToken ct) =>
        {
            if (!IdentityClaims.TryRead(context.User, out var actor)) return Results.Forbid();
            context.Response.Headers.XContentTypeOptions = "nosniff";
            var file = await versions.VersionBytes(actor, tenantId, storeId, id, number, ct);
            return file == null ? Results.NotFound() : Results.File(file.Bytes, file.Type);
        }).RequireRateLimiting("studio-images");
        group.MapPost("/{id:guid}/versions/restore", async (Guid tenantId, Guid storeId, Guid id, RestorePhoto input,
            HttpContext context, IPhotoVersions versions, CancellationToken ct) =>
        {
            if (!IdentityClaims.TryRead(context.User, out var actor)) return Results.Forbid();
            if (!input.Valid || id==Guid.Empty) return Results.BadRequest();
            var result=await versions.RestoreVersion(actor,tenantId,storeId,id,input,ct);
            return result.Status switch
            {
                OriginalResult.Saved => Results.Ok(result.Version),
                OriginalResult.Conflict => Results.Conflict(),
                OriginalResult.Missing => Results.NotFound(),
                _ => Results.BadRequest()
            };
        }).WithMetadata(new RequestSizeLimitAttribute(512));
        group.MapPost("/{id:guid}/versions", async (Guid tenantId, Guid storeId, Guid id, CreatePhotoVersion input,
            HttpContext context, IPhotoVersions versions, CancellationToken ct) =>
        {
            if (!IdentityClaims.TryRead(context.User, out var actor)) return Results.Forbid();
            if (!input.Valid || id == Guid.Empty) return Results.BadRequest();
            try
            {
                var result = await versions.CreateVersion(actor, tenantId, storeId, id, input, ct);
                return result.Status switch
                {
                    OriginalResult.Saved => Results.Ok(result.Version),
                    OriginalResult.Missing => Results.NotFound(),
                    OriginalResult.Conflict => Results.Conflict(),
                    OriginalResult.Invalid => Results.BadRequest(),
                    _ => Results.StatusCode(503)
                };
            }
            catch (Exception ex) when (ex is Amazon.Runtime.AmazonClientException or Amazon.Runtime.AmazonServiceException
                or IOException or HttpRequestException or OperationCanceledException)
            { return Results.StatusCode(503); }
        }).WithMetadata(new RequestSizeLimitAttribute(1024));
        group.MapMethods("/{id:guid}/original", ["GET", "PUT"], Original)
            .WithMetadata(new RequestSizeLimitAttribute(OriginalLimits.Bytes));
        group.MapPost("/retry-transfer", async (Guid tenantId, Guid storeId, DraftReference item,
            HttpContext context, IQuickSync sync, CancellationToken ct) =>
        {
            if (!IdentityClaims.TryRead(context.User, out var actor)) return Results.Forbid();
            if (item.Id == Guid.Empty || item.Revision < 1) return Results.BadRequest();
            try
            {
                var reply = await sync.RetryDelivery(actor,tenantId,storeId,item,ct);
                return reply.State switch
                {
                    "saved" => Results.Ok(reply),
                    "missing" => Results.NotFound(),
                    "conflict" => Results.Conflict(),
                    _ => Results.StatusCode(503)
                };
            }
            catch (Exception ex) when (ex is Amazon.Runtime.AmazonClientException or Amazon.Runtime.AmazonServiceException
                or IOException or HttpRequestException or OperationCanceledException)
            { return Results.StatusCode(503); }
        }).WithMetadata(new RequestSizeLimitAttribute(512));
        group.MapPost("/{id:guid}/sync", async (Guid tenantId, Guid storeId, Guid id, SyncRequest input,
            HttpContext context, IQuickSync sync, CancellationToken ct) =>
        {
            if (!IdentityClaims.TryRead(context.User, out var actor)) return Results.Forbid();
            try
            {
                var result = await sync.Transfer(actor, tenantId, storeId, id, input, ct);
                return result.State switch
                {
                    "missing" => Results.NotFound(),
                    "invalid" => Results.BadRequest(),
                    "unavailable" => Results.StatusCode(503),
                    "saved" or "resume" or "discarded" => Results.Ok(result),
                    _ => Results.Conflict(result)
                };
            }
            catch (Exception ex) when (ex is Amazon.Runtime.AmazonClientException or Amazon.Runtime.AmazonServiceException
                or IOException or HttpRequestException or OperationCanceledException)
            { return Results.StatusCode(503); }
        }).WithMetadata(new RequestSizeLimitAttribute(1_410_000));
        group.MapGet("/{id:guid}/angles/{slot:int:min(0):max(5)}", async (Guid tenantId, Guid storeId, Guid id,
            int slot, HttpContext context, IQuickSync sync, CancellationToken ct) =>
        {
            if (!IdentityClaims.TryRead(context.User, out var actor)) return Results.Forbid();
            try
            {
                var file = await sync.Photo(actor, tenantId, storeId, id, slot,ct);
                context.Response.Headers.XContentTypeOptions = "nosniff";
                return file == null ? Results.NotFound() : Results.File(file.Bytes,file.Type,"angle-" + (slot+1));
            }
            catch (Exception ex) when (ex is Amazon.Runtime.AmazonClientException or Amazon.Runtime.AmazonServiceException
                or IOException or HttpRequestException or OperationCanceledException)
            { return Results.StatusCode(503); }
        });
        group.MapGet("", async (Guid tenantId, Guid storeId, HttpContext context, IStudio studio, CancellationToken ct) =>
        {
            if (!IdentityClaims.TryRead(context.User, out var actor)) return Results.Forbid();
            var first = await studio.Browse(actor, tenantId, storeId, new(1, ""), ct);
            return first == null ? Results.NotFound() : Results.Ok(first.Items);
        });
        // Read-only POST keeps private search terms out of request URLs and access logs.
        group.MapPost("/gallery/review", async (Guid tenantId, Guid storeId, GallerySelection selection,
            HttpContext context, IStudio studio, CancellationToken ct) =>
        {
            if (!IdentityClaims.TryRead(context.User, out var actor)) return Results.Forbid();
            if (!selection.Valid) return Results.BadRequest();
            var rows = await studio.ReviewSelection(actor, tenantId, storeId, selection, ct);
            if (rows == null) return Results.NotFound();
            return rows.Length == 0 ? Results.Conflict() : Results.Ok(rows);
        }).WithMetadata(new RequestSizeLimitAttribute(8192));
        group.MapPost("/gallery", async (Guid tenantId, Guid storeId, GalleryQuery query, HttpContext context, IStudio studio, CancellationToken ct) =>
        {
            if (!IdentityClaims.TryRead(context.User, out var actor)) return Results.Forbid();
            if (!query.Valid) return Results.BadRequest();
            var page = await studio.Browse(actor, tenantId, storeId, query, ct);
            return page == null ? Results.NotFound() : Results.Ok(page);
        }).WithMetadata(new RequestSizeLimitAttribute(2048));
        group.MapGet("/{id:guid}/{size:regex(^(thumbnail|preview)$)}", async (Guid tenantId, Guid storeId, Guid id, string size,
            HttpContext context, IStudio studio, CancellationToken ct) =>
        {
            if (!IdentityClaims.TryRead(context.User, out var actor)) return Results.Forbid();
            var png = await studio.Preview(actor, tenantId, storeId, id, size == "thumbnail", ct);
            context.Response.Headers.XContentTypeOptions = "nosniff";
            return png == null ? Results.NotFound() : Results.File(png, "image/png");
        }).RequireRateLimiting("studio-images");
        group.MapGet("/{id:guid}", async (Guid tenantId, Guid storeId, Guid id, HttpContext context, IStudio studio, CancellationToken ct) =>
        {
            if (!IdentityClaims.TryRead(context.User, out var actor)) return Results.Forbid();
            var draft = await studio.Read(actor, tenantId, storeId, id, ct);
            return draft == null ? Results.NotFound() : Results.Ok(draft);
        });
        group.MapPut("/{id:guid}", async (Guid tenantId, Guid storeId, Guid id, SaveDraft input, HttpContext context, IStudio studio, CancellationToken ct) =>
        {
            if (!IdentityClaims.TryRead(context.User, out var actor)) return Results.Forbid();
            if (!input.Valid || id == Guid.Empty) return Results.BadRequest();
            var result = await studio.Save(actor, tenantId, storeId, id, input, ct);
            if (!result.Allowed) return Results.NotFound();
            if (result.DuplicateField != null)
                return Results.Conflict(new { error = result.DuplicateField == "gtin" ? "duplicate_gtin" : "duplicate_sku", field = result.DuplicateField });
            return result.Saved == null ? Results.Conflict() : Results.Ok(result.Saved);
        }).WithMetadata(new RequestSizeLimitAttribute(330000));
    }

    private static async Task<IResult> Original(Guid tenantId, Guid storeId, Guid id, HttpContext context,
        IOriginals originals, IStoreAuthorization authorization, CancellationToken ct)
    {
        if (!IdentityClaims.TryRead(context.User, out var actor)) return Results.Forbid();
        if (!await authorization.AllowsAsync(actor, tenantId, storeId, StorePermission.EditProducts, ct)) return Results.NotFound();
        var request = context.Request;
        try
        {
            OriginalResult status;
            if (HttpMethods.IsGet(request.Method))
            {
                var result = await originals.Download(actor, tenantId, storeId, id, ct);
                if (result.File is { } file)
                {
                    context.Response.Headers.XContentTypeOptions = "nosniff";
                    var extension = file.Type switch { "image/jpeg" => "jpg", "image/png" => "png", _ => "webp" };
                    return Results.File(file.Bytes, file.Type, "original." + extension);
                }
                status = result.Status;
            }
            else
            {
                if (request.ContentLength is not long length || length <= 0) return Results.BadRequest();
                if (length > OriginalLimits.Bytes) return Results.StatusCode(413);
                if (request.ContentType is not ("image/png" or "image/jpeg" or "image/webp")) return Results.StatusCode(415);
                if (!int.TryParse(request.Headers["X-Draft-Revision"], out var revision) || revision < 1) return Results.BadRequest();
                var bytes = new byte[length];
                await request.Body.ReadExactlyAsync(bytes, ct);
                status = await originals.Attach(actor, tenantId, storeId, id, revision, request.ContentType, bytes, ct);
            }
            return status switch
            {
                OriginalResult.Saved => Results.NoContent(),
                OriginalResult.Missing => Results.NotFound(),
                OriginalResult.Invalid => Results.BadRequest(),
                OriginalResult.Conflict => Results.Conflict(),
                _ => Results.StatusCode(503)
            };
        }
        catch (Exception e) when (e is Amazon.Runtime.AmazonClientException or Amazon.Runtime.AmazonServiceException
            or IOException or HttpRequestException or OperationCanceledException)
        {
            return Results.StatusCode(503);
        }
    }
}
