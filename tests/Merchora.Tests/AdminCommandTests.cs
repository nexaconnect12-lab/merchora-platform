using System.Text;
using Merchora.Api;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting.Internal;
using Xunit;

namespace Merchora.Tests;

public sealed class AdminCommandTests
{
    private const string Seller = "11111111-1111-1111-1111-111111111111";
    private static string Body(string revision = "0") => "{\"operationId\":\"22222222-2222-2222-2222-222222222222\",\"caseId\":\"33333333-3333-3333-3333-333333333333\",\"expectedRevision\":\"" + revision + "\",\"command\":\"Approve\",\"reasonCode\":\"fixture_approve\"}";
    [Theory]
    [InlineData("0")]
    [InlineData("9007199254740993")]
    [InlineData("9223372036854775806")]
    public void RevisionStringsAreLossless(string revision)
    {
        var request = VerificationCommandWire.Parse(Guid.Parse(Seller), Encoding.UTF8.GetBytes(Body(revision)));
        Assert.NotNull(request); Assert.Equal(revision, request.ExpectedRevision.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }
    [Theory]
    [InlineData("")]
    [InlineData("00")]
    [InlineData("-1")]
    [InlineData("+1")]
    [InlineData("1.0")]
    [InlineData("1e2")]
    [InlineData(" 1")]
    [InlineData("9223372036854775807")]
    [InlineData("9223372036854775808")]
    [InlineData("١")]
    public void NoncanonicalOrOverflowRevisionsDeny(string value) => Assert.Null(VerificationCommandWire.Parse(Guid.Parse(Seller), Encoding.UTF8.GetBytes(Body(value))));
    [Theory]
    [InlineData("duplicate")]
    [InlineData("escaped-duplicate")]
    [InlineData("unknown")]
    [InlineData("numeric")]
    [InlineData("enum-number")]
    [InlineData("nested")]
    [InlineData("uppercase-id")]
    [InlineData("empty-id")]
    [InlineData("reason")]
    [InlineData("utf8")]
    [InlineData("oversized")]
    public void ClosedWireDeniesAmbiguity(string mode)
    {
        var text = Body();
        text = mode switch
        {
            "duplicate" => text.Replace("{", "{\"command\":\"Reject\","),
            "escaped-duplicate" => text.Replace("{", "{\"comm\\u0061nd\":\"Reject\","),
            "unknown" => text.Replace("{", "{\"actor\":\"forged\","),
            "numeric" => text.Replace("\"expectedRevision\":\"0\"", "\"expectedRevision\":0"),
            "enum-number" => text.Replace("Approve", "0"),
            "nested" => text.Replace("\"fixture_approve\"", "{}"),
            "uppercase-id" => text.Replace("22222222-2222-2222-2222-222222222222", "AAAAAAAA-2222-2222-2222-222222222222"),
            "empty-id" => text.Replace("22222222-2222-2222-2222-222222222222", Guid.Empty.ToString()),
            "reason" => text.Replace("fixture_approve", "fixture approve"),
            "oversized" => text + new string(' ', 2048), _ => text
        };
        var bytes = Encoding.UTF8.GetBytes(text); if (mode == "utf8") bytes[1] = 255;
        Assert.Null(VerificationCommandWire.Parse(Guid.Parse(Seller), bytes));
    }
    [Fact]
    public async Task ReadOnlyModeRegistersNoCommandSurface()
    {
        await using var factory = new AdminReadFactory(); using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", factory.Token());
        foreach (var path in new[] { "decision-context", "decisions/" + Guid.NewGuid() })
            Assert.Equal(404, (int)(await client.GetAsync("/api/admin/seller-verifications/" + factory.Visible[0] + "/" + path)).StatusCode);
        Assert.Equal(404, (int)(await client.PostAsync("/api/admin/seller-verifications/" + factory.Visible[0] + "/decisions", new StringContent(Body(), Encoding.UTF8, "application/json"))).StatusCode);
        Assert.Null(factory.Services.GetService(typeof(Merchora.Application.IVerificationCommands)));
    }
    [Theory]
    [InlineData("environment")]
    [InlineData("realm")]
    [InlineData("missing")]
    [InlineData("owner")]
    [InlineData("shared")]
    [InlineData("same-role")]
    [InlineData("search-path")]
    public void ActivationRejectsIncompleteOrUnsafeProfiles(string mode)
    {
        var id = new string('a', 32); var password = new string('b', 64);
        string Connection(string role) => $"Host=127.0.0.1;Port=12346;Database=admin_disposable;Username=admin_{role}_{id};Password={password};Search Path=admin_stack_{id}";
        var values = new Dictionary<string, string?> { ["VerificationCommands:Enabled"] = "true", ["VerificationCommands:FixtureId"] = id,
            ["ConnectionStrings:Platform"] = Connection("reader"), ["ConnectionStrings:VerificationReceipts"] = Connection("receipt"), ["ConnectionStrings:VerificationCommands"] = Connection("writer") };
        if (mode == "missing") values.Remove("ConnectionStrings:VerificationReceipts");
        if (mode == "owner") values["ConnectionStrings:VerificationCommands"] = Connection("writer").Replace("admin_writer_" + id, "postgres");
        if (mode == "shared") values["ConnectionStrings:Platform"] = Connection("reader").Replace("admin_disposable", "merchora");
        if (mode == "same-role") values["ConnectionStrings:VerificationReceipts"] = Connection("reader");
        if (mode == "search-path") values["ConnectionStrings:Platform"] = Connection("reader").Replace("admin_stack_" + id, "public");
        var admin = new VerificationAdminSettings("https://localhost:12345/realms/merchora-mfa-admin-" + id,
            "https://localhost:12345/realms/merchora-mfa-public-" + id, "fixture-admin-web");
        if (mode == "realm") admin = admin with { Issuer = "https://localhost:12345/realms/merchora-admin" };
        var environment = new HostingEnvironment { EnvironmentName = mode == "environment" ? "Development" : "VerificationTesting" };
        var config = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        Assert.Throws<InvalidOperationException>(() => VerificationCommandSettings.Read(config, environment, admin));
    }
}
