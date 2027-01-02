using System.Globalization;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Merchora.Domain;

namespace Merchora.Application;

public sealed record PurchaseView(string Name, int DraftRevision, int SourceRevision, ShopInfo Shop, PurchaseInfo? Purchase);
public sealed record PurchaseInfo(int Revision, string Currency, string Retail, string Discounted,
    string Cost, string DiscountAmount, string DiscountPercent);

public sealed record PurchaseAmounts(string Currency, decimal Retail, decimal Discounted, decimal Cost)
{
    public PurchaseInfo Display(int revision)
    {
        var format = Currency is "JPY" or "VND" ? "F0" : "F2";
        string Money(decimal value) => value.ToString(format,CultureInfo.InvariantCulture);
        var discount = Retail - Discounted;
        var percent = decimal.Round(discount * 100m / Retail,2,MidpointRounding.AwayFromZero);
        return new(revision,Currency,Money(Retail),Money(Discounted),Money(Cost),Money(discount),
            percent.ToString("F2",CultureInfo.InvariantCulture));
    }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SavePurchase(Guid ShopId, int ShopRevision, int DraftRevision, int SourceRevision,
    [property: JsonRequired] int ExpectedRevision, string Currency, string Retail, string Discounted, string Cost)
{
    public PurchaseAmounts? Parse()
    {
        if (ShopId == Guid.Empty || ShopRevision <= 0 || DraftRevision <= 0 || SourceRevision <= 0 ||
            ExpectedRevision is < 0 or int.MaxValue || !StoreConfigurationInput.Currencies.Split(' ').Contains(Currency))
            return null;

        // The wire format is invariant decimal text. Never coerce or round seller-entered money.
        var pattern = Currency is "JPY" or "VND" ? @"\A[0-9]{1,12}\z" : @"\A[0-9]{1,12}(?:\.[0-9]{1,2})?\z";
        decimal? Amount(string? value) => value is {Length: <= 15} && Regex.IsMatch(value,pattern)
            ? decimal.Parse(value,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture) : null;
        if (Amount(Retail) is not decimal retail || retail <= 0 ||
            Amount(Discounted) is not decimal discounted || discounted > retail ||
            Amount(Cost) is not decimal cost) return null;
        return new(Currency,retail,discounted,cost);
    }
}

public interface IPurchaseCosts
{
    Task<PurchaseView?> ReadPurchase(IdentityKey actor, Guid tenant, Guid store, Guid draft, CancellationToken ct);
    Task<(SourceResult Status, PurchaseInfo? Purchase)> SavePurchase(IdentityKey actor, Guid tenant, Guid store,
        Guid draft, SavePurchase input, CancellationToken ct);
}
