using System.Collections.Immutable;
using Merchora.Application.Sources;
using static Merchora.Tests.S4Inventory;

namespace Merchora.Tests;

// Test harness only. A path summary or a supplied digest is never a probe result.
internal sealed class S4Coverage
{
    internal sealed record Stamp(string Format, string Owner, Guid Run, string Revision);
    internal sealed record Evidence(Stamp Stamp, Variant Variant, string TestId, SourcePathDisposition Observed);
    internal sealed record Report(ImmutableArray<SourceDepPath> Missing, bool InventoryValid)
    {
        internal bool Complete => InventoryValid && Missing.IsEmpty;
        internal bool ManagedEnabled => false;
    }

    private readonly Stamp stamp;
    private readonly Dictionary<Variant, Evidence> issued = new();
    private bool failed;

    internal S4Coverage(Guid run, string revision)
    {
        if (run == Guid.Empty || string.IsNullOrWhiteSpace(revision)) throw new ArgumentException("Owned run and revision required.");
        stamp = new(S4Inventory.Version, Fixture, run, revision);
    }

    // Only successful, in-process probes can supply evidence to this run. No import or digest-only API.
    internal async Task<Evidence> Observe(Variant variant, string producer, string testId,
        Func<Task<SourcePathDisposition>> probe)
    {
        try
        {
            if (!Variants.Contains(variant) || producer != variant.Producer || string.IsNullOrWhiteSpace(testId) ||
                issued.ContainsKey(variant)) throw new InvalidOperationException("Unexpected coverage producer or variant.");
            var result = await probe();
            if (result != variant.Disposition) throw new InvalidOperationException("Unexpected coverage disposition.");
            var evidence = new Evidence(stamp, variant, testId, result);
            issued.Add(variant, evidence);
            return evidence;
        }
        catch { failed = true; throw; }
    }

    internal static bool Exact<T>(IEnumerable<T> expected, IEnumerable<T> actual) where T : notnull
    {
        var required = expected.ToHashSet();
        var supplied = actual.Take(required.Count + 1).ToArray();
        return supplied.Length == required.Count && required.SetEquals(supplied);
    }

    internal bool VerifyGuarded(IEnumerable<Evidence> observations)
    {
        var expected = Variants.Where(v => v.Disposition == SourcePathDisposition.Guarded).ToArray();
        var actual = observations.Take(expected.Length + 1).ToArray();
        return !failed && expected.Length > 0 && issued.Count == expected.Length &&
            Exact(expected, actual.Select(x => x.Variant)) && actual.All(x => x.Stamp == stamp &&
                x.Observed == SourcePathDisposition.Guarded && issued.TryGetValue(x.Variant, out var original) &&
                ReferenceEquals(original, x));
    }

    internal Report Verify(IEnumerable<Variant> declared, IEnumerable<Role> roles, IEnumerable<Instance> instances,
        IEnumerable<Evidence> observations, bool managedEnabled)
    {
        var rows = declared.Take(Variants.Length + 1).ToArray();
        var evidence = observations.Take(Variants.Length + 1).ToArray();
        var valid = !failed && !managedEnabled && Exact(Roles, roles) && Exact(Instances, instances) &&
            Exact(Variants, rows) && rows.Length == Variants.Length && evidence.Length == Variants.Length;
        var missing = ImmutableArray.CreateBuilder<SourceDepPath>();
        foreach (var path in Enum.GetValues<SourceDepPath>())
        {
            var expected = Variants.Where(x => x.Path == path).ToArray();
            var actual = evidence.Where(x => x.Variant.Path == path).ToArray();
            if (expected.Aggregate((SourcePathAction)0, (mask, v) => mask | v.Action) != SourceCutoverInventory.Required(path) ||
                !Exact(expected, rows.Where(x => x.Path == path)) || !Exact(expected, actual.Select(x => x.Variant)) ||
                actual.Any(x => x.Stamp != stamp || x.Observed != x.Variant.Disposition ||
                    !issued.TryGetValue(x.Variant, out var original) || !ReferenceEquals(original, x)))
                missing.Add(path);
        }
        return new(missing.ToImmutable(), valid);
    }
}
