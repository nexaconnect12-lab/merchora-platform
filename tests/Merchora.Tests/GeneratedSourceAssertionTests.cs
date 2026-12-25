using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Merchora.Application.Sources;
using Merchora.Infrastructure;
using Xunit;

namespace Merchora.Tests;

public sealed class GeneratedSourceAssertionTests
{
    [Theory]
    [InlineData("signature")] [InlineData("algorithm")] [InlineData("purpose")] [InlineData("kid")]
    [InlineData("service")] [InlineData("audience")] [InlineData("duplicate")] [InlineData("metadata")]
    public void ClosedRs256SourceProfileRefusesAlternateCryptographicAndPurposeMetadata(string fault)
    {
        using var signer = RSA.Create(2048); var f = new OfflineSourceAdmissionTests.Fixture();
        var key = Convert.ToBase64String(signer.ExportSubjectPublicKeyInfo());
        var source = f.IdentitySource with { Approval = f.IdentitySource.Approval with { KeyDigest = SourceAcquisitionWire.KeyDigest(key) } };
        var assertion = f.Identity with { Stamp = f.Identity.Stamp with { KeyDigest = source.Approval.KeyDigest } };
        var profile = new GeneratedSourceProfile(source.Id, source.Generation, "https://127.0.0.1:45678/private/source/assert", "generated-source-key", key, new('a', 64));
        var good = GeneratedSourceFixture.Sign(signer, source, SourceClaim.Identity, assertion);
        Assert.Equal(SourceAdmissionRules.IdentityDigest(assertion), SourceAdmissionRules.IdentityDigest(SourceAcquisitionWire.Verify<SourceIdentityAssertion>(good, profile, source, SourceClaim.Identity, OfflineSourceAdmissionTests.Now).Fact));
        Assert.ThrowsAny<Exception>(() => SourceAcquisitionWire.Verify<SourceIdentityAssertion>(GeneratedSourceFixture.Sign(signer, source, SourceClaim.Identity, assertion, fault), profile, source, SourceClaim.Identity, OfflineSourceAdmissionTests.Now));
    }

    [Theory]
    [InlineData("number")] [InlineData("leading-zero")] [InlineData("overflow")] [InlineData("escaped-key")]
    [InlineData("duplicate")] [InlineData("unknown")] [InlineData("missing")] [InlineData("utf8")] [InlineData("oversize")]
    [InlineData("offset")] [InlineData("fraction")] [InlineData("date-alias")]
    public void CanonicalClosedWireRejectsAmbiguousOrUnboundedFacts(string fault)
    {
        var f = new OfflineSourceAdmissionTests.Fixture();
        var bytes = SourceAcquisitionWire.Encode(f.Identity); var text = Encoding.UTF8.GetString(bytes);
        Assert.Equal(text, Encoding.UTF8.GetString(SourceAcquisitionWire.Encode(SourceAcquisitionWire.Decode<SourceIdentityAssertion>(bytes))));
        var bad = fault switch
        {
            "number" => text.Replace("\"SourceGeneration\":\"17\"", "\"SourceGeneration\":17", StringComparison.Ordinal),
            "leading-zero" => text.Replace("\"SourceGeneration\":\"17\"", "\"SourceGeneration\":\"017\"", StringComparison.Ordinal),
            "overflow" => text.Replace("\"SourceGeneration\":\"17\"", "\"SourceGeneration\":\"9223372036854775808\"", StringComparison.Ordinal),
            "escaped-key" => text.Replace("\"SourceGeneration\"", "\"SourceGeneratio\\u006e\"", StringComparison.Ordinal),
            "duplicate" => text.Replace("\"SourceGeneration\":\"17\"", "\"SourceGeneration\":\"17\",\"SourceGeneration\":\"17\"", StringComparison.Ordinal),
            "unknown" => text.Insert(1, "\"trusted\":true,"),
            "missing" => text.Replace("\"SourceGeneration\":\"17\",", "", StringComparison.Ordinal),
            "oversize" => new string('x', 16385),
            "offset" => text.Replace(".000000Z", ".000000+00:00", StringComparison.Ordinal),
            "fraction" => text.Replace(".000000Z", ".0000001Z", StringComparison.Ordinal),
            "date-alias" => text.Replace(".000000Z", "Z", StringComparison.Ordinal),
            _ => text
        };
        var malformed = Encoding.UTF8.GetBytes(bad); if (fault == "utf8") malformed[3] = 0xff;
        Assert.ThrowsAny<Exception>(() => SourceAcquisitionWire.Decode<SourceIdentityAssertion>(malformed));
    }

    [Fact]
    public void WireKeepsGenerationsAboveJavascriptSafeIntegerExactAndPrivateToStringRedacted()
    {
        var f = new OfflineSourceAdmissionTests.Fixture(); var i = f.Identity with { Stamp = f.Identity.Stamp with { SourceGeneration = 9007199254740993 } };
        Assert.Equal(9007199254740993, SourceAcquisitionWire.Decode<SourceIdentityAssertion>(SourceAcquisitionWire.Encode(i)).Stamp.SourceGeneration);
        var pending = new SourceAcquisitionPending(Guid.NewGuid(), new(f.Acquisition, f.Request, new('a', 64), SourceAcquisitionWire.Recipient), new('b', 64), new('c', 64));
        Assert.Equal(nameof(SourceAcquisitionPending), pending.ToString());
    }

    [Fact]
    public void GeneratedNetworkRejectsRemoteOrAmbiguousEndpointsAndNonEnrolledProfiles()
    {
        using var key = RSA.Create(2048); using var client = ReviewV2SecurityFactory.Certificate("merchora-source-client-" + Guid.NewGuid().ToString("N"), true);
        var a = new GeneratedSourceProfile(Guid.NewGuid(), 17, "https://127.0.0.1:45678/private/source/assert", "generated-key", Convert.ToBase64String(key.ExportSubjectPublicKeyInfo()), new('a', 64));
        var b = a with { SourceId = Guid.NewGuid() };
        foreach (var endpoint in new[] { "https://example.test/private/source/assert", "http://127.0.0.1:45678/private/source/assert", "https://localhost:45678/private/source/assert",
            "https://127.0.0.1:443/private/source/assert", "https://user@127.0.0.1:45678/private/source/assert", "https://127.0.0.1:45678/private/source/assert?key=x",
            "https://127.0.0.1:45678/private/source/assert#x", "https://127.0.0.1:45678/private/source/../source/assert", "https://127.0.0.1:45678/private/source/%61ssert" })
            Assert.Throws<ArgumentException>(() => new GeneratedSourceNetwork([a with { Endpoint = endpoint }, b], client));
        Assert.Throws<ArgumentException>(() => new GeneratedSourceNetwork([a, a], client));
        Assert.Throws<ArgumentException>(() => new GeneratedSourceNetwork([a], client));
        Assert.Throws<ArgumentException>(() => new GeneratedSourceNetwork([a with { KeyId = "https://keys.test" }, b], client));
    }
}
