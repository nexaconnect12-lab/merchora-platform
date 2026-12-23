using Merchora.Application;
using Microsoft.EntityFrameworkCore;

namespace Merchora.Infrastructure;

public sealed class StudioEvidence
{
    public Guid TenantId { get; init; }
    public Guid StoreId { get; init; }
    public Guid DraftId { get; init; }
    public int Revision { get; init; }
    public required string Field { get; init; }
    public string? Previous { get; init; }
    public string? Value { get; init; }
    public bool Confirmed { get; init; }
    public required string Origin { get; init; }
    public string? Evidence { get; init; }
    public DateTimeOffset RecordedAt { get; init; }
}

public sealed partial class Studio
{
    private void Record(StudioDraft row, string field, string? before, string? after, bool wasConfirmed,
        bool confirmed, string? origin, string? evidence = null)
    {
        if (before == after && wasConfirmed == confirmed && evidence == null) return;
        db.Add(new StudioEvidence {
            TenantId=row.TenantId, StoreId=row.StoreId, DraftId=row.Id, Revision=row.Revision+1,
            Field=field, Previous=before, Value=after, Confirmed=confirmed,
            Origin=before == after && !wasConfirmed && confirmed ? "Confirmation" : origin ?? "Seller",
            Evidence=evidence?.Trim(), RecordedAt=DateTimeOffset.UtcNow
        });
    }

    private Task<EvidenceEntry[]> History(StudioDraft row, CancellationToken ct) =>
        db.Set<StudioEvidence>().AsNoTracking().Where(e => e.TenantId == row.TenantId &&
            e.StoreId == row.StoreId && e.DraftId == row.Id && e.Revision <= row.Revision)
            .OrderByDescending(e => e.Revision).ThenBy(e => e.Field).Take(100)
            .Select(e => new EvidenceEntry(e.Revision,e.Field,e.Previous,e.Value,e.Confirmed,e.Origin,e.Evidence,e.RecordedAt))
            .ToArrayAsync(ct);
}
