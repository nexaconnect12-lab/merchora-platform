using System.Security.Cryptography;
using System.Text;
using Merchora.Application.Sources;
using Merchora.Infrastructure;
using Xunit;
using static Merchora.Tests.S4Inventory;
using static Merchora.Tests.S4Coverage;

namespace Merchora.Tests;

public sealed class OfflineS4InventoryTests
{
    // Synthetic probe results test the verifier only. Nothing is written to the cutover ledger.
    private static async Task<(S4Coverage Run, Evidence[] Evidence)> SyntheticRun()
    {
        var run = new S4Coverage(Guid.NewGuid(), "fixture-revision");
        var results = new List<Evidence>();
        foreach (var row in Variants)
            results.Add(await run.Observe(row, row.Producer, "synthetic." + row.Entry, () => Task.FromResult(row.Disposition)));
        return (run, results.ToArray());
    }

    [Fact]
    public void FrozenManifestCoversEveryContractActionAndSurface()
    {
        Assert.Equal(15, Enum.GetValues<SourceDepPath>().Length);
        Assert.Equal(47, Variants.Select(x => (x.Path, x.Action)).Distinct().Count());
        Assert.Equal(Variants.Length, Variants.Select(x => (x.Path, x.Action, x.Surface, x.Entry)).Distinct().Count());
        Assert.Equal(Instances.Length, Instances.Select(x => x.Name).Distinct().Count());
        Assert.Equal(Roles.Length, Roles.Select(x => x.Name).Distinct().Count());
        Assert.True(Exact(Instances.Select(x => x.Name), Variants.Select(x => x.Surface).Distinct()));
        foreach (var path in Enum.GetValues<SourceDepPath>())
        {
            var actions = Variants.Where(x => x.Path == path).Select(x => x.Action).Aggregate((x, y) => x | y);
            Assert.Equal(SourceCutoverInventory.Required(path), actions);
        }
        Assert.All(Variants, v =>
        {
            Assert.True(Enum.IsDefined(v.Action));
            Assert.True(v.Disposition is SourcePathDisposition.Guarded or SourcePathDisposition.Fenced);
            Assert.False(string.IsNullOrWhiteSpace(v.Producer));
            if (v.Disposition == SourcePathDisposition.Guarded)
                Assert.Contains(Instances, x => x.Name == v.Surface && x.Count > 0);
        });
    }

    [Fact]
    public void FrozenVersionRequiresExplicitReviewForVariantOrRoleDrift()
    {
        var lines = Roles.Select(x => $"{x.Name}|{x.Retained}")
            .Concat(Instances.Select(x => $"{x.Name}|{x.Count}"))
            .Concat(Variants.Select(x => $"{(int)x.Path}|{(int)x.Action}|{x.Surface}|{x.Entry}|{x.Disposition}|{x.Producer}"));
        var snapshot = string.Join("\n", lines.Prepend(Fixture).Prepend(S4Inventory.Version));
        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(snapshot)));
        Assert.True(hash == "7fd9c9c9046b693adbf1352afa490f20e0dd0dc3310bcbf2c098406f3d943312", $"Manifest {hash} ({Variants.Length} variants, {Roles.Length} roles, {Instances.Length} surfaces)");
    }

    [Fact]
    public void EveryGeneratedProfileHasAnExplicitDisposition()
    {
        var names = Enum.GetNames<ReviewStorageRole>().Select(x => "review_" + x.ToLowerInvariant())
            .Concat(Enum.GetNames<ReviewV2PrivateRole>().Select(x => "review_private_" + x.ToLowerInvariant()))
            .Concat(Enum.GetNames<SourceStorageRole>().Select(x => "source_" + x.ToLowerInvariant()))
            .Concat(["verification_reader", "verification_writer", "verification_receipt"]);
        Assert.True(Exact(Roles.Select(x => x.Name), names));
    }

    [Fact]
    public async Task FullSyntheticCoverageIsOrderIndependentAndNeverEnables()
    {
        var (run, evidence) = await SyntheticRun();
        var report = run.Verify(Variants.Reverse(), Roles.Reverse(), Instances.Reverse(), evidence.Reverse(), false);
        Assert.True(report.Complete);
        Assert.Empty(report.Missing);
        Assert.False(report.ManagedEnabled);
        Assert.False(run.Verify(Variants, Roles, Instances, evidence, true).Complete);
    }

    [Fact]
    public async Task NoRoleLossAdditionDuplicationOrDispositionChange()
    {
        var (run, evidence) = await SyntheticRun();
        bool Valid(IEnumerable<Role> rows) => run.Verify(Variants, rows, Instances, evidence, false).Complete;
        foreach (var role in Roles)
        {
            Assert.False(Valid(Roles.Remove(role)));
            Assert.False(Valid(Roles.Replace(role, role with { Retained = !role.Retained })));
        }
        Assert.False(Valid(Roles.Add(new("unknown", true))));
        Assert.False(Valid(Roles.Add(Roles[0])));
    }

    [Fact]
    public async Task MissingInstanceEvenWhenAbsentAndExtraLiveStoreFail()
    {
        var (run, evidence) = await SyntheticRun();
        bool Valid(IEnumerable<Instance> rows) => run.Verify(Variants, Roles, rows, evidence, false).Complete;
        foreach (var instance in Instances)
        {
            Assert.False(Valid(Instances.Remove(instance)));
            Assert.False(Valid(Instances.Replace(instance, instance with { Count = instance.Count + 1 })));
        }
        Assert.False(Valid(Instances.Add(new("store.unknown", 1))));
        Assert.False(Valid(Instances.Add(Instances[0])));
    }

    [Fact]
    public async Task EachMissingVariantOrEvidenceBlocksItsParentEvenOnMixedPaths()
    {
        var (run, evidence) = await SyntheticRun();
        foreach (var row in Variants)
        {
            var missing = run.Verify(Variants.Remove(row), Roles, Instances, evidence, false);
            var unobserved = run.Verify(Variants, Roles, Instances, evidence.Where(x => x.Variant != row), false);
            Assert.Contains(row.Path, missing.Missing);
            Assert.Contains(row.Path, unobserved.Missing);
            Assert.False(missing.Complete || unobserved.Complete);
        }
    }

    [Fact]
    public async Task ExtraDuplicateUnknownOrMisclassifiedVariantsFail()
    {
        var (run, evidence) = await SyntheticRun();
        bool Valid(IEnumerable<Variant> rows) => run.Verify(rows, Roles, Instances, evidence, false).Complete;
        var first = Variants[0];
        Assert.False(Valid(Variants.Add(first)));
        Assert.False(Valid(Variants.Add(first with { Entry = "alternate" })));
        Assert.False(Valid(Variants.SetItem(0, Variants[1])));
        Assert.False(Valid(Variants.SetItem(0, first with { Path = (SourceDepPath)99 })));
        Assert.False(Valid(Variants.SetItem(0, first with { Action = SourcePathAction.Send })));
        Assert.False(Valid(Variants.SetItem(0, first with { Disposition = SourcePathDisposition.Fenced })));
        Assert.False(Valid(Variants.SetItem(0, first with { Disposition = SourcePathDisposition.Blocked })));
    }

    [Fact]
    public async Task ReusedStaleAndFabricatedEvidenceCannotCertifyAnotherRun()
    {
        var (run, evidence) = await SyntheticRun();
        var other = await SyntheticRun();
        var first = evidence[0];
        bool Valid(IEnumerable<Evidence> rows) => run.Verify(Variants, Roles, Instances, rows, false).Complete;
        Assert.False(Valid(other.Evidence));
        Assert.False(Valid(evidence.Append(first)));
        Assert.False(Valid(evidence.Skip(1).Append(evidence[1])));
        foreach (var invalid in new[] { first with { }, other.Evidence[0],
            first with { TestId = new string('a', 64) },
            first with { Observed = SourcePathDisposition.Blocked },
            first with { Stamp = first.Stamp with { Revision = "stale" } },
            first with { Stamp = first.Stamp with { Format = "old" } },
            first with { Stamp = first.Stamp with { Owner = "other" } } })
            Assert.False(Valid(evidence.Skip(1).Append(invalid)));
    }

    [Fact]
    public async Task WrongProducerBlockedProbeAndDuplicateAttemptInvalidateRun()
    {
        var first = Variants[0];
        foreach (var (producer, result) in new[] { ("unknown", first.Disposition),
            (first.Producer, SourcePathDisposition.Blocked), (first.Producer, SourcePathDisposition.Fenced) })
        {
            var run = new S4Coverage(Guid.NewGuid(), "fixture-revision");
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                run.Observe(first, producer, "negative", () => Task.FromResult(result)));
        }
        var full = await SyntheticRun();
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            full.Run.Observe(first, first.Producer, "duplicate", () => Task.FromResult(first.Disposition)));
        Assert.False(full.Run.Verify(Variants, Roles, Instances, full.Evidence, false).Complete);
    }
}
