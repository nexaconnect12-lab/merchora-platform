using Merchora.Application;
using Microsoft.EntityFrameworkCore;

namespace Merchora.Infrastructure;

public sealed partial class Studio
{
    public async Task<SourceResult> RecordQuote(IdentityKey actor,Guid tenant,Guid store,Guid draft,SaveQuote input,CancellationToken ct)
    {
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        var revision=await LockSourcing(actor,tenant,store,draft,ct);
        if(revision==null) return SourceResult.Missing;
        var row=await Options(tenant,store,draft).AsTracking().SingleOrDefaultAsync(v=>v.Id==input.Id,ct);
        if(row==null) return SourceResult.Missing;
        var prices=row.Quotes??[];
        if(row.Archived || revision!=input.DraftRevision || row.Price is not {} price ||
            price.VariantRevision!=row.Revision || price.DraftRevision!=revision ||
            price.Pin!=await CostBasis(actor,tenant,store,draft,ct) ||
            (prices.SingleOrDefault(q=>q.Channel==input.Channel)?.Revision??0)!=input.ExpectedRevision ||
            input.ConvertPrice(price,AvailabilityTime()) is not {} quote) return SourceResult.Conflict;
        row.Quotes=[..prices.Where(q=>q.Channel!=input.Channel),quote];
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return SourceResult.Saved;
    }
}
