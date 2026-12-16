using System.Text.RegularExpressions;
using Merchora.Application;
using Merchora.Domain;
using Merchora.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Merchora.Api;

public sealed class VerificationCommandSettings
{
    public required string FixtureId { get; init; }
    public required string Reader { get; init; }
    public required string Receipts { get; init; }
    public required string Writer { get; init; }
    public override string ToString() => nameof(VerificationCommandSettings);
    public static VerificationReasonCatalog FixtureReasons() => new(Enum.GetValues<VerificationCommand>()
        .Select(command => new VerificationReasonRule("fixture_" + command.ToString().ToLowerInvariant(), command)));

    public static VerificationCommandSettings? Read(IConfiguration configuration, IHostEnvironment environment, VerificationAdminSettings? admin)
    {
        if (!configuration.GetValue<bool>("VerificationCommands:Enabled")) return null;
        try
        {
            var id = configuration["VerificationCommands:FixtureId"] ?? "";
            if (!environment.IsEnvironment("VerificationTesting") || admin is null || id.Length != 32 || !Regex.IsMatch(id, "^[a-f0-9]{32}$") ||
                admin.Client != "fixture-admin-web" || !Uri.TryCreate(admin.Issuer, UriKind.Absolute, out var issuer) ||
                issuer.Scheme != "https" || issuer.Host != "localhost" || issuer.Port <= 1024 || issuer.UserInfo.Length != 0 || issuer.Query.Length != 0 || issuer.Fragment.Length != 0 ||
                issuer.AbsolutePath != "/realms/merchora-mfa-admin-" + id || admin.PublicIssuer != issuer.GetLeftPart(UriPartial.Authority) + "/realms/merchora-mfa-public-" + id)
                throw new InvalidOperationException();
            var reader = Connection(configuration.GetConnectionString("Platform"), "admin_reader_", id);
            var receipts = Connection(configuration.GetConnectionString("VerificationReceipts"), "admin_receipt_", id);
            var writer = Connection(configuration.GetConnectionString("VerificationCommands"), "admin_writer_", id);
            if (reader.Port != receipts.Port || reader.Port != writer.Port) throw new InvalidOperationException();
            return new() { FixtureId = id, Reader = reader.ConnectionString, Receipts = receipts.ConnectionString, Writer = writer.ConnectionString };
        }
        catch { throw new InvalidOperationException("Only the complete generated disposable command profile is supported."); }
    }

    private static NpgsqlConnectionStringBuilder Connection(string? source, string prefix, string id)
    {
        var value = new NpgsqlConnectionStringBuilder(source ?? "");
        if (value.Host != "127.0.0.1" || value.Port <= 1024 || value.Database != "admin_disposable" || value.Username != prefix + id ||
            value.SearchPath != "admin_stack_" + id || value.IncludeErrorDetail || value.LogParameters || !string.IsNullOrEmpty(value.Options) ||
            value.Password is not { Length: 64 } password || !Regex.IsMatch(password, "^[a-fA-F0-9]{64}$")) throw new InvalidOperationException();
        return new() { Host = value.Host, Port = value.Port, Database = value.Database, Username = value.Username, Password = password,
            SearchPath = value.SearchPath, Pooling = false, Timeout = 2, CommandTimeout = 5, IncludeErrorDetail = false, LogParameters = false };
    }

    public VerificationCommandConnections Connections() => new(Options(Reader), Options(Receipts), Options(Writer));
    private static DbContextOptions<PlatformDbContext> Options(string source) => new DbContextOptionsBuilder<PlatformDbContext>().UseNpgsql(source)
        .UseLoggerFactory(Microsoft.Extensions.Logging.Abstractions.NullLoggerFactory.Instance).EnableSensitiveDataLogging(false).EnableDetailedErrors(false).Options;
}

public sealed class VerificationCommandBoundary(VerificationCommandSettings settings) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken); deadline.CancelAfter(TimeSpan.FromSeconds(10));
        try
        {
            foreach (var (source, kind) in new[] { (settings.Reader, "reader"), (settings.Receipts, "receipt"), (settings.Writer, "writer") })
                await VerificationCommandRoleBoundary.ValidateAsync(source, "admin_stack_" + settings.FixtureId, kind, deadline.Token);
        }
        catch { throw new InvalidOperationException("Disposable command database boundary validation failed."); }
    }
    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
