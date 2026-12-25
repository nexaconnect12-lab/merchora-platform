namespace Merchora.Domain;

public enum Provenance { Unknown, AiSuggested, OcrExtracted, BarcodeDerived, ReferenceVerified, UserEntered, UserConfirmed }
public enum DraftStatus { Draft, Approved }
public sealed record ProductFact(string Value, Provenance Source, string? Evidence = null);

// Studio owns drafts; approving a draft never creates a public listing.
public sealed class ProductDraft
{
    private readonly Dictionary<string, ProductFact> facts = new(StringComparer.OrdinalIgnoreCase);
    public Guid Id { get; private set; }
    public Guid TenantId { get; private set; }
    public Guid StoreId { get; private set; }
    public DraftStatus Status { get; private set; }
    public IReadOnlyDictionary<string, ProductFact> Facts => facts.AsReadOnly();

    public ProductDraft(Guid tenantId, Guid storeId)
    {
        if (tenantId == Guid.Empty || storeId == Guid.Empty) throw new ArgumentException("Tenant and store are required.");
        Id = Guid.NewGuid(); TenantId = tenantId; StoreId = storeId;
    }

    public void SetFact(string field, ProductFact fact, bool explicitUserEdit = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(field);
        ArgumentNullException.ThrowIfNull(fact);
        ArgumentException.ThrowIfNullOrWhiteSpace(fact.Value);
        if (!Enum.IsDefined(fact.Source)) throw new ArgumentOutOfRangeException(nameof(fact));
        if (facts.TryGetValue(field, out var current) && current.Source == Provenance.UserConfirmed && !explicitUserEdit)
            throw new InvalidOperationException("User-confirmed information requires an explicit user edit.");
        facts[field] = fact;
        Status = DraftStatus.Draft; // Every change invalidates approval.
    }

    public static readonly IReadOnlyList<string> Details = Array.AsReadOnly(new[] {
        "brand", "category", "model", "description", "sellerSku", "manufacturerSku", "gtin", "subcategory", "unit", "tags", "color", "size", "material", "condition", "length", "width", "height", "weight", "capacity", "strapDrop", "sleeveLength", "care", "origin", "warranty"
    });

    public void ClearDetail(string field, bool explicitUserEdit = false)
    {
        if (!Details.Contains(field))
            throw new ArgumentException("Only optional details can be cleared.", nameof(field));
        if (facts.TryGetValue(field, out var current) && current.Source == Provenance.UserConfirmed && !explicitUserEdit)
            throw new InvalidOperationException("User-confirmed information requires an explicit user edit.");
        if (facts.Remove(field)) Status = DraftStatus.Draft;
    }

    public void Approve()
    {
        if (!facts.TryGetValue("name", out var name) || name.Source != Provenance.UserConfirmed)
            throw new InvalidOperationException("Confirm the product name before approval.");
        Status = DraftStatus.Approved;
    }
}
