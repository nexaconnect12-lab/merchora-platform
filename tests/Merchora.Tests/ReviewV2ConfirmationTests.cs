using System.Text;
using System.Text.Json.Nodes;
using Merchora.Application.ReviewV2;
using Xunit;

namespace Merchora.Tests;

public sealed class ReviewV2ConfirmationTests
{
    private static readonly Guid Id=Guid.Parse("00000000-0000-0000-0000-000000000001");
    private static string Path=>"/api/admin/v2/reviewer-enrollments/"+Id.ToString("D")+"/confirmation-context";
    private static JsonObject Body()=>new(){["contractVersion"]="2",["enrollmentId"]=Id.ToString("D"),["generation"]="1",["revision"]="9007199254740993",["authorityBindingDigest"]=new string('a',64),
        ["targetAlias"]="Generated reviewer",["scopeAlias"]="Generated review scope",["capabilityCodes"]=new JsonArray("review.complete","review.read")};
    private static bool Valid(JsonObject value){Assert.True(ReviewV2Wire.TryRoute("GET",Path,out var route));return ReviewV2Wire.ValidateSuccess(route!,Encoding.UTF8.GetBytes(value.ToJsonString()));}
    [Fact]
    public void ExactConfirmationRouteHasSecurityPurposeAndNoWriteSemantics(){Assert.True(ReviewV2Wire.TryRoute("GET",Path,out var route));Assert.Equal(ReviewV2Purpose.SecurityManagement,route!.Purpose);Assert.False(route.IsPost);
        foreach(var invalid in new[]{Path+"/",Path+"?latest=1",Path.Replace("confirmation-context","Confirmation-context"),Path.Replace("/api/","/API/"),Path.Replace("/reviewer-enrollments/","/seller-verifications/")})Assert.False(ReviewV2Wire.TryRoute("GET",invalid,out _));Assert.False(ReviewV2Wire.TryRoute("POST",Path,out _));}
    [Fact]
    public void ProjectionIsClosedAndLosslessWithNoPrivateOrProofFields(){Assert.True(Valid(Body()));foreach(var name in new[]{"subject","humanReference","scopeId","sourceId","accessToken","mfaAttestationRef"}){var b=Body();b[name]="private";Assert.False(Valid(b));}
        var number=Body();number["revision"]=9007199254740993L;Assert.False(Valid(number));var target=Body();target["enrollmentId"]=Guid.NewGuid().ToString("D");Assert.False(Valid(target));}
    [Fact]
    public void AliasesAndCapabilitiesHaveExactBoundsAndStableOrdering(){foreach(var alias in new[]{"", " private", "private\nvalue",new string('a',81)}){var b=Body();b["targetAlias"]=alias;Assert.False(Valid(b));}
        foreach(var codes in new[]{new JsonArray("review.read","review.complete"),new JsonArray("review.read","review.read"),new JsonArray("provider.admin")}){var b=Body();b["capabilityCodes"]=codes;Assert.False(Valid(b));}
        var empty=Body();empty["capabilityCodes"]=new JsonArray();Assert.True(Valid(empty));}
}
