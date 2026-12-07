using System.Security.Claims;
using Merchora.Application;
using Merchora.Domain;

namespace Merchora.Api;

internal static class IdentityClaims
{
    public static bool TryRead(ClaimsPrincipal principal, out IdentityKey identity)
    {
        identity = new("", "");
        var issuers = principal.FindAll("iss").ToArray();
        var subjects = principal.FindAll("sub").ToArray();
        if (principal.Identity?.IsAuthenticated != true || issuers.Length != 1 || subjects.Length != 1 ||
            !UserProfile.IsValidIdentity(issuers[0].Value, subjects[0].Value)) return false;
        identity = new(issuers[0].Value, subjects[0].Value);
        return true;
    }
}
