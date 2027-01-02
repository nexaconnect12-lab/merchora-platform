using System.Text.Json.Serialization;

namespace Merchora.Application;

public sealed record DocumentInfo(Guid Id, string Kind, string Type, int Length, DateTimeOffset Added,
    bool Delivered, bool Archived, int Revision);
public sealed record DocumentsView(string Name, int DraftRevision, int SourceRevision, ShopInfo Shop,
    bool Enabled, DocumentInfo[] Items);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record DocumentScope(Guid ShopId, int DraftRevision, int SourceRevision, int ShopRevision)
{
    public bool Valid() => ShopId != Guid.Empty && DraftRevision > 0 && SourceRevision > 0 && ShopRevision > 0;
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SetArchive(DocumentScope Scope, Guid Id, int Revision, [property: JsonRequired] bool Archived);

public interface ISourceDocuments
{
    Task<DocumentsView?> Documents(IdentityKey actor, Guid tenant, Guid store, Guid draft, CancellationToken ct);
    Task<OriginalResult> UploadDocument(IdentityKey actor, Guid tenant, Guid store, Guid draft, DocumentScope scope,
        Guid id, string kind, string type, byte[] bytes, CancellationToken ct);
    Task<(OriginalResult Status, OriginalFile? File)> DownloadDocument(IdentityKey actor, Guid tenant, Guid store,
        Guid draft, Guid id, CancellationToken ct);
    Task<OriginalResult> ArchiveDocument(IdentityKey actor, Guid tenant, Guid store, Guid draft, SetArchive input,
        CancellationToken ct);
}
