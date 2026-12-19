using Merchora.Api;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace Merchora.Tests;

public sealed class DevelopmentIdentityMetadataTests
{
    private sealed class Environment(string name) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;
        public string ApplicationName { get; set; } = "fixture";
        public string ContentRootPath { get; set; } = ".";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
    private static IConfiguration Settings(string authority, string? metadata) => new ConfigurationBuilder().AddInMemoryCollection(
        new Dictionary<string, string?> { ["Identity:Authority"] = authority, ["Identity:DevelopmentMetadataAddress"] = metadata }).Build();

    [Fact]
    public void UnconfiguredBackchannelDoesNotAlterNormalConfiguration() =>
        Assert.Null(DevelopmentIdentityMetadata.Address(Settings("https://identity.example/realms/public", null), new Environment("Production")));

    [Fact]
    public void ExplicitLocalDevelopmentBackchannelPreservesCanonicalIssuer()
    {
        const string address = "http://localhost:8080/realms/merchora/.well-known/openid-configuration";
        Assert.Equal(address, DevelopmentIdentityMetadata.Address(Settings("https://localhost:8443/realms/merchora", address), new Environment("Development")));
    }

    [Theory]
    [InlineData("Production", "https://localhost:8443/realms/merchora", "http://localhost:8080/realms/merchora/.well-known/openid-configuration")]
    [InlineData("Development", "https://identity.example/realms/merchora", "http://localhost:8080/realms/merchora/.well-known/openid-configuration")]
    [InlineData("Development", "http://localhost:8443/realms/merchora", "http://localhost:8080/realms/merchora/.well-known/openid-configuration")]
    [InlineData("Development", "https://localhost:8443/realms/merchora", "http://localhost:8080/realms/other/.well-known/openid-configuration")]
    [InlineData("Development", "https://localhost:8443/realms/merchora", "http://localhost:8081/realms/merchora/.well-known/openid-configuration")]
    [InlineData("Development", "https://localhost:8443/realms/merchora", "http://localhost:8080/realms/merchora/.well-known/openid-configuration?redirect=1")]
    [InlineData("Development", "https://localhost:8443/realms/merchora", "http://localhost:8080/realms/merchora/.well-known/openid-configuration#fragment")]
    [InlineData("Development", "https://user@localhost:8443/realms/merchora", "http://localhost:8080/realms/merchora/.well-known/openid-configuration")]
    public void UnsafeOverrideFailsClosed(string environment, string issuer, string metadata) =>
        Assert.Throws<InvalidOperationException>(() => DevelopmentIdentityMetadata.Address(Settings(issuer, metadata), new Environment(environment)));
}
