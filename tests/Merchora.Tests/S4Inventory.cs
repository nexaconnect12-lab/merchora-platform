using System.Collections.Immutable;
using Merchora.Application.Sources;
using static Merchora.Application.Sources.SourceDepPath;
using static Merchora.Application.Sources.SourcePathAction;
using static Merchora.Application.Sources.SourcePathDisposition;

namespace Merchora.Tests;

// Frozen target for the combined disposable sweep. This is not an activation capability.
internal static class S4Inventory
{
    internal const string Version = "s4-owned/1";
    internal const string Fixture = "combined-admin";
    internal sealed record Role(string Name, bool Retained);
    internal sealed record Instance(string Name, int Count);
    internal sealed record Variant(SourceDepPath Path, SourcePathAction Action, string Surface,
        string Entry, SourcePathDisposition Disposition, string Producer);

    // Independent of the role enums: adding a generated profile must break the census.
    internal static readonly ImmutableArray<Role> Roles = RoleSet(true,
        "review_managedreader review_managedcompletion review_manageddecision review_managedlifecyclereader " +
        "review_managedsession review_managedsessionissuer review_candidateissuer review_candidatesession " +
        "review_challengereader review_challengereserve review_challengecancel review_challengeconsent review_challengeclaim " +
        "review_claimedreader review_candidateroot review_candidatestep review_stepreader review_stepconsumer " +
        "source_admission source_withdrawal source_authentication source_acquisition")
        .Concat(RoleSet(false, "review_reader review_completion review_input review_lifecycle review_decision review_lifecyclev2 " +
        "review_lifecyclereaderv2 review_brokeracquisitionv2 review_securitywebv2 review_private_session review_private_broker " +
        "review_private_source review_private_outbox verification_reader verification_writer verification_receipt " +
        "source_reader source_materializer source_auditreader")).ToImmutableArray();

    private static IEnumerable<Role> RoleSet(bool retained, string names) =>
        names.Split(' ').Select(name => new Role(name, retained));

    // Explicit zeroes distinguish an observed absence from a missing observation.
    internal static readonly ImmutableArray<Instance> Instances =
    [
        new("store.postgres", 1), new("host.fixture", 1), new("host.source", 1),
        new("client.operator", 1), new("client.candidate", 1), new("client.incident", 1), new("client.source", 1),
        new("host.business-api", 0), new("host.security-api", 0), new("host.broker", 0),
        new("host.security-web", 0), new("host.review-web", 0), new("host.admin-web", 0),
        new("host.legacy-api", 0), new("host.supplier", 0), new("host.restore", 0),
        new("store.security-intents", 0), new("store.review-sqlite", 0), new("store.legacy-sessions", 0),
        new("client.legacy", 0), new("client.review-web", 0), new("client.security-web", 0),
        new("worker.outbox", 0), new("worker.renewal", 0), new("worker.materializer", 0)
    ];

    internal static readonly ImmutableArray<Variant> Variants = Expand();

    private static ImmutableArray<Variant> Expand()
    {
        const SourcePathAction reads = Read | Receipt, writes = Write | Replay | Receipt;
        const SourcePathAction web = Restore | Read | Prepare | Dispatch | Replay | Callback;
        var rows = ImmutableArray.CreateBuilder<Variant>();
        void Add(SourceDepPath path, SourcePathAction actions, SourcePathDisposition disposition,
            string surface, string entry, string producer)
        {
            foreach (var action in Enum.GetValues<SourcePathAction>().Where(a => actions.HasFlag(a)))
                rows.Add(new(path, action, surface, entry, disposition, producer));
        }
        Add(BusinessReads, reads, Guarded, "store.postgres", "direct.review-context", "business-read");
        Add(BusinessReads, Read, Guarded, "store.postgres", "direct.completer-context", "business-read");
        Add(BusinessReads, reads, Fenced, "host.business-api", "hosted.review", "route-fence");
        Add(Completion, writes, Guarded, "store.postgres", "direct.completion", "completion");
        Add(Completion, writes, Fenced, "host.business-api", "hosted.completion", "route-fence");
        foreach (var edge in new[] { "approve", "reject", "suspend", "reopen-rejected", "reopen-suspended" })
            Add(Decision, writes, Guarded, "store.postgres", "direct." + edge, "decision");
        Add(Decision, writes, Fenced, "host.business-api", "hosted.decision", "route-fence");
        Add(LifecycleReads, reads, Guarded, "store.postgres", "direct.lifecycle", "lifecycle-read");
        Add(LifecycleReads, Read, Guarded, "store.postgres", "direct.confirmation", "lifecycle-read");
        Add(LifecycleReads, reads, Fenced, "host.security-api", "hosted.lifecycle", "route-fence");
        Add(LifecycleReads, Read, Fenced, "host.fixture", "direct.withdrawn-target-exception", "adapter-fence");
        foreach (var action in new[] { "validate-mfa", "independent-review", "activate" })
            Add(LifecycleWrites, writes, Guarded, "store.postgres", "direct." + action, "step-consumption");
        foreach (var action in new[] { "identity-binding", "suspend", "revoke", "recovery" })
            Add(LifecycleWrites, writes, Fenced, "host.fixture", "direct." + action, "adapter-fence");
        Add(LifecycleWrites, writes, Fenced, "host.security-api", "hosted.transitions", "route-fence");
        Add(CandidateBroker, Prepare, Guarded, "host.fixture", "private.challenge", "challenge");
        foreach (var stage in new[] { "reserve", "cancel", "consent", "claim", "root", "step" })
            Add(CandidateBroker, Write, Guarded, "store.postgres", "private." + stage, "candidate-proof");
        Add(CandidateBroker, Callback, Guarded, "host.fixture", "private.generated-mfa", "claimed-callback");
        Add(CandidateBroker, Prepare | Callback | Write, Fenced, "host.broker", "hosted.provider-exchange", "route-fence");
        Add(CandidateBroker, Write, Fenced, "host.broker", "private.replace-release", "adapter-fence");
        foreach (var actor in new[] { "operator", "candidate" })
        {
            Add(SecuritySessions, Prepare | Restore, Guarded, "store.postgres", "private." + actor, "session");
            Add(SecuritySessions, Prepare, Guarded, "store.postgres", "private.revoke-" + actor, "session");
        }
        Add(SecuritySessions, Restore | Prepare | Replay, Fenced, "store.security-intents", "private.intent", "store-fence");
        Add(SecuritySessions, Dispatch | Replay, Fenced, "host.security-api", "private.rpc-settlement", "route-fence");
        Add(SecuritySessions, Dispatch, Fenced, "host.security-api", "private.token-release", "route-fence");
        Add(SecurityBff, web, Fenced, "host.security-web", "hosted.security", "host-fence");
        Add(SecurityBff, web, Fenced, "store.security-intents", "private.cached-security", "store-fence");
        Add(BusinessBff, web, Fenced, "host.review-web", "hosted.business", "host-fence");
        Add(BusinessBff, web, Fenced, "store.review-sqlite", "private.cached-business", "store-fence");
        Add(LegacyReads, reads, Fenced, "host.admin-web", "legacy.browser", "host-fence");
        Add(LegacyReads, reads, Fenced, "host.legacy-api", "legacy.api", "route-fence");
        Add(LegacyReads, reads, Fenced, "store.postgres", "legacy.reader", "credential-fence");
        Add(LegacyWrites, writes, Fenced, "host.legacy-api", "legacy.commands", "route-fence");
        Add(LegacyWrites, writes, Fenced, "host.fixture", "legacy.internal", "adapter-fence");
        Add(LegacyWrites, writes, Fenced, "store.postgres", "legacy.raw-sql", "credential-fence");
        Add(SourceAdmission, Write | Replay, Guarded, "host.source", "hosted.admit", "source-service");
        Add(SourceAdmission, Write | Replay, Guarded, "host.source", "hosted.withdraw", "source-service");
        Add(SourceAdmission, Write | Replay, Fenced, "host.fixture", "direct.trusted-admission", "adapter-fence");
        Add(SourceAdmission, Renew, Fenced, "worker.renewal", "background.re-admission", "worker-fence");
        Add(Supplier, Read | Write, Fenced, "host.supplier", "hosted.input", "host-fence");
        Add(Supplier, Read | Write, Fenced, "store.postgres", "direct.input", "credential-fence");
        Add(Outbox, Claim | Send | Settle, Fenced, "worker.outbox", "background.delivery", "worker-fence");
        Add(Outbox, Claim | Send | Settle, Fenced, "store.postgres", "private.outbox", "credential-fence");
        Add(Recovery, Renew, Fenced, "worker.renewal", "background.renewal", "worker-fence");
        Add(Recovery, Restore, Fenced, "worker.materializer", "background.manifest", "worker-fence");
        Add(Recovery, Restore, Fenced, "host.restore", "hosted.restore", "host-fence");
        Add(Recovery, Restore, Fenced, "store.postgres", "direct.downgrade", "credential-fence");
        Add(SecurityBff, Restore | Callback, Fenced, "client.security-web", "hosted.security-client", "client-fence");
        Add(BusinessBff, Restore | Callback, Fenced, "client.review-web", "hosted.review-client", "client-fence");
        Add(LegacyReads, reads, Fenced, "client.legacy", "legacy.client", "client-fence");
        Add(LegacyReads, reads, Fenced, "store.legacy-sessions", "legacy.session", "store-fence");
        Add(LegacyWrites, writes, Fenced, "client.legacy", "legacy.old-binary", "client-fence");
        foreach (var client in new[] { "operator", "candidate", "source", "incident" })
            Add(SourceAdmission, Write | Replay, Guarded, "client." + client, "private." + client, "source-credential");
        return rows.ToImmutable();
    }
}
