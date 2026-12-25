using Npgsql;

namespace Merchora.Infrastructure;

public enum ReviewV2PrivateRole { Session, Broker, Source, Outbox }
public static class ReviewV2LifecyclePrivileges
{
    internal static string[] LifecycleSelects => ["ReviewScopes", "ReviewAuthorities", "ReviewEnrollments", "ReviewOperations", "ReviewV2DecisionGrants",
        "ReviewV2Sessions", "ReviewV2LifecycleSources", "ReviewV2Containments", "ReviewV2SubjectFences", "ReviewV2LifecycleStates", "ReviewV2Challenges",
        "ReviewV2ProofRoots", "ReviewV2ProofSteps", "ReviewV2LifecycleReceipts", "ReviewV2Consumptions", "ReviewV2DenialEffects"];
    internal static Dictionary<string, string[]> LifecycleUpdates => new()
    {
        ["ReviewScopes"] = ["LockMarker"], ["ReviewAuthorities"] = ["LockMarker", "Active", "State", "LifecycleRevision"],
        ["ReviewEnrollments"] = ["LockMarker", "Revision", "State", "Payload", "TargetGrantDigest"], ["ReviewV2DecisionGrants"] = ["LockMarker"],
        ["ReviewV2Sessions"] = ["LockMarker", "Revoked", "Epoch"], ["ReviewV2LifecycleSources"] = ["LockMarker"],
        ["ReviewV2Containments"] = ["LockMarker", "Version", "RecoveryBlocked"], ["ReviewV2SubjectFences"] = ["LockMarker", "Epoch", "RecoveryBlocked"],
        ["ReviewV2LifecycleStates"] = ["ReviewPinPayload"], ["ReviewV2ProofSteps"] = ["Withdrawn"], ["ReviewV2ProofRoots"] = ["Withdrawn"],
        ["ReviewV2Challenges"] = ["Withdrawn"]
    };
    private static string[] Selects(ReviewV2PrivateRole role) => role switch
    {
        ReviewV2PrivateRole.Session => ["ReviewV2Sessions", "ReviewV2SessionSecrets"],
        ReviewV2PrivateRole.Broker => ["ReviewV2Sessions", "ReviewV2LifecycleSources", "ReviewV2Challenges", "ReviewV2ProofRoots", "ReviewV2ProofSteps"],
        ReviewV2PrivateRole.Source => ["ReviewV2LifecycleSources"],
        ReviewV2PrivateRole.Outbox => ["ReviewV2DenialEffects", "ReviewV2Containments", "ReviewV2SubjectFences"],
        _ => throw new ArgumentException("Unknown private role.")
    };
    private static string[] Inserts(ReviewV2PrivateRole role) => role switch
    {
        ReviewV2PrivateRole.Session => ["ReviewV2Sessions", "ReviewV2SessionSecrets"],
        ReviewV2PrivateRole.Broker => ["ReviewV2Challenges", "ReviewV2ProofRoots", "ReviewV2ProofSteps"],
        ReviewV2PrivateRole.Source or ReviewV2PrivateRole.Outbox => [], _ => throw new ArgumentException("Unknown private role.")
    };
    private static Dictionary<string, string[]> Updates(ReviewV2PrivateRole role) => role switch
    {
        ReviewV2PrivateRole.Session => new() { ["ReviewV2Sessions"] = ["LockMarker", "Revoked", "Epoch"] },
        ReviewV2PrivateRole.Broker => new() { ["ReviewV2Challenges"] = ["Attempts", "Withdrawn"], ["ReviewV2ProofRoots"] = ["Withdrawn"], ["ReviewV2ProofSteps"] = ["Withdrawn"] },
        // Source replacement/withdrawal needs the later audited epoch-invalidation integration; no raw source update shortcut.
        ReviewV2PrivateRole.Source => [],
        ReviewV2PrivateRole.Outbox => new() { ["ReviewV2DenialEffects"] = ["Version", "StatePayload"],
            ["ReviewV2Containments"] = ["LockMarker"], ["ReviewV2SubjectFences"] = ["LockMarker"] },
        _ => throw new ArgumentException("Unknown private role.")
    };
    public static Task GrantAsync(NpgsqlConnection owner, string schema, string name, ReviewV2PrivateRole role, CancellationToken ct = default)
        => ReviewPersistencePrivileges.GrantProfileAsync(owner, schema, name, Selects(role), Inserts(role), Updates(role), ct);
    public static async Task ValidateAsync(NpgsqlConnection connection, string schema, ReviewV2PrivateRole role, CancellationToken ct = default){
        if(await SourceCutoverFence.Quarantined(connection,schema,ct))throw new InvalidOperationException("Unintegrated private profile is fenced.");
        await ReviewPersistencePrivileges.ValidateProfileAsync(connection, schema, Selects(role), Inserts(role), Updates(role), ct);
    }
}
