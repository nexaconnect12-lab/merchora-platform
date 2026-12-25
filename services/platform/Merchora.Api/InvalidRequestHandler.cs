using Microsoft.AspNetCore.Diagnostics;

namespace Merchora.Api;

// Development binding errors must retain their client-error status without exposing body/exception details.
public sealed class InvalidRequestHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        if (exception is not BadHttpRequestException request || request.StatusCode is not (400 or 413 or 415)) return false;
        context.Response.StatusCode = request.StatusCode;
        await context.Response.WriteAsJsonAsync(new { error = "invalid_request" }, ct);
        return true;
    }
}
