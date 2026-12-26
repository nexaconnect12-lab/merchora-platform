using System.Text.Json.Serialization;

namespace Merchora.Application;

public sealed record ListingOption(string Size,string Color,string Currency,string Price);
public sealed record ListingPreview(string Title,string Description,int Photo,string Mode,ListingOption[] Options);
public sealed record StoreListing(string Channel,int Revision,string Status,string Binding,ListingPreview Preview);
public sealed record ListingView(string Channel,int Revision,string Status,bool Stale,string Binding,string? Blocker,ListingPreview Preview);
public sealed record ListingPanel(bool CanApprove,ListingView[] Channels);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ListingCommand(int DraftRevision,int ProductRevision,string Channel,[property:JsonRequired]int ExpectedRevision,
    string Binding,string Action,string Title,string Description,bool Confirmed)
{
    public bool Valid() => DraftRevision>0 && ProductRevision>0 && ExpectedRevision is >=0 and <int.MaxValue &&
        Channel is "store" or "shopee" or "lazada" or "tiktok" && Binding is {Length:64} &&
        Action is "save" or "submit" or "approve" or "reject" or "archive" &&
        Confirmed && SourceText.Valid(Title,120) && Title.Length>0 && SourceText.Valid(Description,2000,true) && Description.Length>0;
}
