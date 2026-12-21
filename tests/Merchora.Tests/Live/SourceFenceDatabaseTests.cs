using System.Diagnostics;
using System.Net;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using System.Text.Json;
using Merchora.Application;
using Merchora.Application.Sources;
using Merchora.Infrastructure;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;
using Xunit;
using static Merchora.Tests.OfflineReviewEligibilityTests;
using static Merchora.Tests.S4Inventory;

namespace Merchora.Tests.Live;

public sealed partial class ReviewPersistenceDatabaseTests
{
    private readonly List<string> verificationProfiles = [];

    // Start before constructing the fixture. Count hosts actually built, including the two
    // mTLS assertion servers. A second listener or an extra job must fail the entire sweep.
    private sealed class FenceCensus : IObserver<DiagnosticListener>, IObserver<KeyValuePair<string, object?>>, IDisposable
    {
        private readonly List<IDisposable> subscriptions = [];
        private readonly List<IHost> hosts = [];
        private readonly IDisposable all;
        internal FenceCensus() => all = DiagnosticListener.AllListeners.Subscribe(this);
        public void OnNext(DiagnosticListener listener)
        {
            if (listener.Name == "Microsoft.Extensions.Hosting")
                subscriptions.Add(listener.Subscribe(this, name => name == "HostBuilt"));
        }
        public void OnNext(KeyValuePair<string, object?> value)
        {
            if (value.Key == "HostBuilt" && value.Value is IHost host) hosts.Add(host);
        }
        public void OnCompleted() { }
        public void OnError(Exception error) => throw new InvalidOperationException("Host census failed.");
        public void Dispose()
        {
            all.Dispose();
            foreach (var subscription in subscriptions) subscription.Dispose();
        }

        internal Instance[] Inspect(SourceApiState state)
        {
            using var client = state.Host.Client(SourceServicePurpose.Operator);
            Assert.Equal(3, hosts.Count);
            var addresses = new HashSet<string>();
            var observed = new List<string> { "host.fixture" };
            var assertions = 0;
            foreach (var host in hosts)
            {
                var services = host.Services;
                var server = services.GetRequiredService<IServer>();
                var address = server.Features.Get<IServerAddressesFeature>()!.Addresses.Single();
                var uri = new Uri(address);
                Assert.True(uri.IsLoopback && uri.Scheme == "https" && addresses.Add(address));
                var routes = services.GetRequiredService<EndpointDataSource>().Endpoints.Cast<RouteEndpoint>()
                    .Select(e => e.RoutePattern.RawText).ToArray();
                if (uri == client.BaseAddress)
                {
                    Assert.True(S4Coverage.Exact(new[] { "/health/live" }, routes.Select(r => r!)));
                    observed.Add("host.source");
                }
                else
                {
                    Assert.True(S4Coverage.Exact(new[] { "/private/source/assert" }, routes.Select(r => r!)));
                    assertions++;
                }
                foreach (var job in services.GetServices<IHostedService>())
                    Assert.StartsWith("Microsoft.AspNetCore.", job.GetType().Assembly.GetName().Name!, StringComparison.Ordinal);
            }
            Assert.Equal(2, assertions);
            Assert.True(S4Coverage.Exact(Enum.GetValues<SourceServicePurpose>(), state.Host.ClientProfiles));
            Assert.True(S4Coverage.Exact(state.Host.ClientProfiles, state.Host.Sessions.Keys));
            foreach (var purpose in state.Host.ClientProfiles) observed.Add("client." + purpose.ToString().ToLowerInvariant());
            Assert.True(S4Coverage.Exact(new[] { "owner", "server.pfx", "source-client.pfx" },
                Directory.EnumerateFileSystemEntries(state.Host.OwnedRoot).Select(p => Path.GetFileName(p)!)));
            using var process = Process.GetCurrentProcess();
            Assert.DoesNotContain(process.Modules.Cast<ProcessModule>(), m => m.ModuleName.Contains("sqlite", StringComparison.OrdinalIgnoreCase));
            Assert.Equal(0, OwnedChildCount());
            return CountSurfaces(observed);
        }
    }

    // Count only children of this testhost. No command lines, environment or process
    // names are recorded. The owned fixture runs in process and needs no child workers.
    private static int OwnedChildCount()
    {
        if (OperatingSystem.IsLinux())
            return Directory.GetDirectories("/proc/self/task").Sum(dir =>
            {
                try { return File.ReadAllText(Path.Combine(dir, "children")).Split(' ', StringSplitOptions.RemoveEmptyEntries).Length; }
                catch (DirectoryNotFoundException) when (!Directory.Exists(dir)) { return 0; }
            });
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("Owned process census unavailable.");
        using var snapshot = CreateToolhelp32Snapshot(2, 0);
        if (snapshot.IsInvalid) throw new InvalidOperationException("Process census unavailable.");
        var item = new ProcessEntry { Size = (uint)Marshal.SizeOf<ProcessEntry>() };
        if (!Process32FirstW(snapshot, ref item)) throw new InvalidOperationException("Empty process census.");
        var count = 0;
        using var current = Process.GetCurrentProcess();
        var started = current.StartTime;
        do
        {
            if (item.Parent != Environment.ProcessId) continue;
            try
            {
                using var child = Process.GetProcessById((int)item.Pid);
                if (!child.HasExited && child.StartTime >= started)
                {
                    // Windows may allocate a console host for the test runner. Exclude only
                    // the OS binary, never an application with the same file name.
                    if (string.Equals(child.MainModule?.FileName, Path.Combine(Environment.SystemDirectory, "conhost.exe"),
                        StringComparison.OrdinalIgnoreCase)) continue;
                    count++;
                }
            }
            catch (ArgumentException) { /* Child already exited. */ }
        }
        while (Process32NextW(snapshot, ref item));
        Assert.Equal(18, Marshal.GetLastWin32Error()); // ERROR_NO_MORE_FILES
        return count;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ProcessEntry
    {
        public uint Size, Usage, Pid;
        public nuint Heap;
        public uint Module, Threads, Parent;
        public int Priority;
        public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Name;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern SafeFileHandle CreateToolhelp32Snapshot(uint flags, uint pid);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool Process32FirstW(SafeFileHandle handle, ref ProcessEntry entry);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool Process32NextW(SafeFileHandle handle, ref ProcessEntry entry);

    private static Instance[] CountSurfaces(List<string> observed)
    {
        // Independent list of absent components covered by the exclusive host, client,
        // filesystem, job and database checks. Never manufacture a zero for a new surface.
        string[] absent = ["host.business-api", "host.security-api", "host.broker", "host.security-web",
            "host.review-web", "host.admin-web", "host.legacy-api", "host.supplier", "host.restore",
            "store.security-intents", "store.review-sqlite", "store.legacy-sessions", "client.legacy",
            "client.review-web", "client.security-web", "worker.outbox", "worker.renewal", "worker.materializer"];
        return observed.GroupBy(x => x).Select(g => new Instance(g.Key, g.Count()))
            .Concat(absent.Select(name => new Instance(name, 0))).ToArray();
    }

    private async Task<Instance[]> Census(SourceApiState state, FenceCensus census)
    {
        await using var db = Owner();
        Assert.False(await db.Set<SourceManagedScopeRow>().AnyAsync(x => x.Enabled));
        Assert.False(await db.Set<ReviewV2SecurityWebRow>().AnyAsync());
        Assert.False(await db.Set<ReviewV2DenialEffectRow>().AnyAsync());
        Assert.False(await db.Set<SourceMaterializationRow>().AnyAsync());
        Assert.False(await db.Set<SourceManifestRow>().AnyAsync(x => !x.RecoveryBlocked || x.Cursor != 0 || x.LocalMaterialized));
        var stores = sources.Values.Concat(privateSources.Values).Concat(sourceConnections.Values).Concat(verificationProfiles)
            .Select(c => new NpgsqlConnectionStringBuilder(c))
            .Select(b => (b.Host, b.Port, b.Database, b.SearchPath)).Distinct().Count();
        var instances = census.Inspect(state).Append(new Instance("store.postgres", stores)).ToArray();
        Assert.True(S4Coverage.Exact(Instances, instances));
        return instances;
    }

    private async Task StageFences(SourceApiState state, FenceCensus census)
    {
        await Census(state, census);
        var retired = Roles.Where(r => !r.Retained).Select(r => r.Name + "_" + id).ToHashSet();
        var credentials = sources.Values.Concat(privateSources.Values).Concat(sourceConnections.Values).Concat(verificationProfiles)
            .Select(c => new NpgsqlConnectionStringBuilder(c) { Pooling = false })
            .Where(b => retired.Contains(b.Username!)).ToArray();
        Assert.True(S4Coverage.Exact(retired, credentials.Select(b => b.Username!)));
        var open = new List<NpgsqlConnection>();
        try
        {
            foreach (var profile in credentials)
            {
                var connection = new NpgsqlConnection(profile.ConnectionString);
                open.Add(connection);
                await connection.OpenAsync();
            }
            await StageDeclaredRoles();
            foreach (var connection in open)
            {
                await using var probe = new NpgsqlCommand("SELECT 1", connection);
                await Assert.ThrowsAnyAsync<NpgsqlException>(async () => await probe.ExecuteScalarAsync());
            }
            foreach (var profile in credentials)
            {
                await using var fresh = new NpgsqlConnection(profile.ConnectionString);
                var refusal = await Assert.ThrowsAsync<PostgresException>(() => fresh.OpenAsync());
                Assert.Equal("28000", refusal.SqlState);
            }
        }
        finally { foreach (var connection in open) await connection.DisposeAsync(); }
        await Census(state, census);
        await Cutover().StageAsync(G(1), G(9800), retired.ToArray());
        await using var db = Owner();
        var migrations = (await db.Database.GetAppliedMigrationsAsync()).ToArray();
        var previous = migrations.TakeWhile(m => !m.EndsWith("_SourceStagedCutover", StringComparison.Ordinal)).Last();
        var blocked = await Assert.ThrowsAsync<PostgresException>(() => db.GetService<IMigrator>().MigrateAsync(previous));
        Assert.Equal(PostgresErrorCodes.CheckViolation, blocked.SqlState);
        Assert.Equal("Staged source downgrade refused", blocked.MessageText);
        Assert.True(migrations.SequenceEqual(await db.Database.GetAppliedMigrationsAsync()));
    }

    private Func<Task<SourceStoreResult>>? trustedRetry;

    private async Task VerifyFences(SourceApiState state, FenceCensus census, S4Coverage run, List<S4Coverage.Evidence> results)
    {
        var before = await SweepHistory();
        var business = await BusinessSnapshot();
        var live = await Census(state, census);
        var retired = (await CatalogInventory()).Where(r => !r.Retained).Select(r => r.Name).ToHashSet();
        using var client = state.Host.Client(SourceServicePurpose.Operator);
        foreach (var variant in Variants.Where(v => v.Disposition == SourcePathDisposition.Fenced))
        {
            var (producer, path, role) = FenceTarget(variant);
            results.Add(await run.Observe(variant, producer, nameof(SwbCombined) + "." + producer, async () =>
            {
                if (role is not null) Assert.Contains(role, retired);
                if (variant.Surface is not ("host.fixture" or "store.postgres"))
                    Assert.Equal(0, live.Single(i => i.Name == variant.Surface).Count);
                if (path is not null)
                {
                    using var get = await client.GetAsync(path);
                    using var post = await client.PostAsync(path, new StringContent("{}"));
                    Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
                    Assert.Equal(HttpStatusCode.NotFound, post.StatusCode);
                }
                switch (variant.Entry)
                {
                    case "direct.trusted-admission":
                        Assert.NotNull((await trustedRetry!()).Error);
                        break;
                    case "direct.identity-binding":
                    case "direct.suspend":
                    case "direct.revoke":
                        var action = variant.Entry switch
                        {
                            "direct.suspend" => ReviewerLifecycleAction.Suspend,
                            "direct.revoke" => ReviewerLifecycleAction.Revoke,
                            _ => ReviewerLifecycleAction.BindIdentity
                        };
                        var command = await LbiRequest(action, variant.Action == SourcePathAction.Replay &&
                            action == ReviewerLifecycleAction.BindIdentity ? G(9901) : null, addProof: false);
                        Assert.False((await LbiSend(command)).Succeeded);
                        break;
                }
                return SourcePathDisposition.Fenced;
            }));
        }
        Assert.True(before == await SweepHistory() && business == await BusinessSnapshot());
        await SweepEffects(3);
        var rolesNow = await CatalogInventory();
        var report = run.Verify(Variants, rolesNow, await Census(state, census), results,
            (await Cutover().InspectAsync(G(1))).ManagedEnabled);
        Assert.True(report.Complete);
        Assert.Equal(103, results.Count(r => r.Observed == SourcePathDisposition.Fenced));
        Assert.Equal(47, results.Select(r => (r.Variant.Path, r.Variant.Action)).Distinct().Count());
        foreach (var group in results.GroupBy(r => r.Variant.Path))
        {
            // A mixed path has guarded operations. Its digest commits to every fenced variant too.
            var disposition = group.Any(x => x.Observed == SourcePathDisposition.Guarded)
                ? SourcePathDisposition.Guarded : SourcePathDisposition.Fenced;
            await Cutover().ObserveAsync(G(1), new(group.Key, SourceCutoverInventory.Required(group.Key),
                disposition, SourceStorageCodec.Hash(JsonSerializer.Serialize(group.ToArray()))));
        }
        var final = await Cutover().InspectAsync(G(1));
        Assert.True(final.Complete && !final.ManagedEnabled);
        await Census(state, census);
        if (Environment.GetEnvironmentVariable("MERCHORA_S4_REPORT") == "1")
        {
            foreach (var row in results)
            {
                var v = row.Variant;
                Console.WriteLine("S4_OBS " + JsonSerializer.Serialize(new[]
                {
                    row.Stamp.Run.ToString("N"), row.Stamp.Revision, row.Stamp.Format, row.Stamp.Owner,
                    $"DEP-{(int)v.Path:D2}", v.Action.ToString(), v.Surface, v.Entry, row.TestId,
                    row.Observed.ToString(), H(JsonSerializer.Serialize(row))
                }));
            }
        }
    }

    private (string Producer, string? Path, string? Role) FenceTarget(Variant v)
    {
        var business = $"/api/admin/v2/seller-verifications/{seller.Id:D}/cases/{review.Id:D}";
        var security = $"/api/admin/v2/reviewer-enrollments/{candidate.Id:D}";
        var receipt = "/operations/" + G(9901).ToString("D");
        var lookup = v.Action == SourcePathAction.Receipt;
        return v.Entry switch
        {
            "hosted.review" => ("route-fence", business + (lookup ? receipt : "/review-context"), "review_reader"),
            "hosted.completion" => ("route-fence", business + (lookup ? receipt : "/completions"), "review_completion"),
            "hosted.decision" => ("route-fence", business + (lookup ? receipt : "/decisions"), "review_decision"),
            "hosted.lifecycle" => ("route-fence", security + (lookup ? receipt : "/transition-context"), "review_lifecyclereaderv2"),
            "hosted.transitions" => ("route-fence", security + (lookup ? receipt : "/transitions"), "review_lifecyclev2"),
            "hosted.provider-exchange" => ("route-fence", "/private/review-v2/candidate/" + v.Action, "review_brokeracquisitionv2"),
            "private.rpc-settlement" or "private.token-release" => ("route-fence", "/private/review-v2/sessions", "review_private_session"),
            "legacy.api" or "legacy.commands" => ("route-fence", "/api/admin/seller-verifications", "verification_reader"),
            "direct.withdrawn-target-exception" => ("adapter-fence", security + "/confirmation-context", "review_lifecyclereaderv2"),
            "direct.identity-binding" or "direct.suspend" or "direct.revoke" or "direct.recovery" =>
                ("adapter-fence", security + (lookup ? receipt : "/transitions"), "review_lifecyclev2"),
            "private.replace-release" => ("adapter-fence", "/private/review-v2/candidate", "review_private_broker"),
            "legacy.internal" => ("adapter-fence", null, "verification_writer"),
            "direct.trusted-admission" => ("adapter-fence", null, null),
            "legacy.reader" => ("credential-fence", null, lookup ? "verification_receipt" : "verification_reader"),
            "legacy.raw-sql" => ("credential-fence", null, "verification_writer"),
            "direct.input" => ("credential-fence", null, "review_input"),
            "private.outbox" => ("credential-fence", null, "review_private_outbox"),
            "direct.downgrade" => ("credential-fence", null, "source_materializer"),
            "private.intent" or "private.cached-security" => ("store-fence", "/admin/security", "review_securitywebv2"),
            "private.cached-business" => ("store-fence", "/admin/review-v2", "review_reader"),
            "legacy.session" => ("store-fence", "/admin", "verification_reader"),
            "hosted.security" => ("host-fence", "/admin/security", "review_securitywebv2"),
            "hosted.business" => ("host-fence", "/admin/review-v2", "review_reader"),
            "legacy.browser" => ("host-fence", "/admin", "verification_reader"),
            "hosted.input" => ("host-fence", "/private/review-v2/input", "review_input"),
            "hosted.restore" => ("host-fence", "/private/review-v2/recovery", "source_materializer"),
            "background.delivery" => ("worker-fence", "/private/review-v2/outbox", "review_private_outbox"),
            "background.manifest" => ("worker-fence", "/private/review-v2/recovery", "source_materializer"),
            "background.re-admission" or "background.renewal" => ("worker-fence", "/private/source-service/renew", null),
            "hosted.security-client" => ("client-fence", "/admin/security/callback", "review_securitywebv2"),
            "hosted.review-client" => ("client-fence", "/admin/review-v2/callback", "review_reader"),
            "legacy.client" or "legacy.old-binary" => ("client-fence", "/admin/callback", "verification_reader"),
            _ => throw new InvalidOperationException("Unknown fence.")
        };
    }
}
