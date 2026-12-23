using Merchora.Domain;
using System.Globalization;

namespace Merchora.Application;

public sealed record EvidenceEntry(int Revision, string Field, string? Previous, string? Value,
    bool Confirmed, string Origin, string? Evidence, DateTimeOffset RecordedAt);

internal static class StudioDetails
{
    private static bool Measure(string value, params string[] units)
    {
        var parts = value.Split(' ');
        if (parts.Length != 2 || !units.Contains(parts[1])) return false;
        var number = parts[0].Split('.');
        return number.Length <= 2 && number[0].Length is >= 1 and <= 7 &&
            (number.Length == 1 || number[1].Length is >= 1 and <= 3) &&
            number.All(n => n.All(char.IsAsciiDigit)) &&
            decimal.TryParse(parts[0],NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var amount) && amount > 0;
    }

    public static bool Compatible(ProductDraft draft, FactEdit[] edits)
    {
        string Current(string key) => edits.FirstOrDefault(e => e.Field == key)?.Value.Trim()
            ?? draft.Facts.GetValueOrDefault(key)?.Value ?? "";
        var category = Current("category").ToLowerInvariant();
        return (Current("capacity") == "" || category is "drinkware" or "kitchen") &&
            (Current("strapDrop") == "" || category == "bags") &&
            (Current("sleeveLength") == "" || category == "apparel");
    }

    public static bool Check(string field, string value, string? origin, string? evidence, bool confirm)
    {
        if (origin != null && !ValidOrigin(field,value,origin)) return false;
        if (value.Length == 0) return evidence == null && origin == null;
        if (field is "care" or "origin" or "warranty")
            return confirm && evidence?.Trim().Length is >= 3 and <= 240 && evidence.Length <= 240 &&
                !evidence.Any(char.IsControl) && !value.Equals(evidence.Trim(),StringComparison.OrdinalIgnoreCase);
        if (evidence != null) return false;
        return field switch {
            "unit" => value is "piece" or "pair" or "pack" or "box" or "set" or "kg" or "g" or "L" or "mL" or "m",
            "condition" => value is "New" or "Used" or "Refurbished",
            "weight" => Measure(value,"g","kg","oz","lb"),
            "length" or "width" or "height" or "strapDrop" or "sleeveLength" => Measure(value,"mm","cm","m","in"),
            "capacity" => Measure(value,"mL","L"),
            "tags" => Tags(value.Split(',',StringSplitOptions.TrimEntries)),
            _ => true
        };
    }

    private static bool Tags(string[] tags) => tags.Length <= 10 && tags.All(t => t.Length is >= 1 and <= 32) &&
        tags.Distinct(StringComparer.OrdinalIgnoreCase).Count() == tags.Length;

    // Reported input channels are separate from seller confirmation and never assert external verification.
    private static bool ValidOrigin(string field, string value, string origin) => origin switch {
        "Barcode" => field == "gtin",
        "OCR" => field is "name" or "brand" or "model" or "category" or "description" or "sellerSku" or "manufacturerSku",
        "Mock DEMO-01" => (field,value) is ("name","Orchard test mug") or ("brand","Orchard Demo") or
            ("model","OM-01") or ("category","Drinkware") or ("description","Mock catalog example of a mug with a handle."),
        "Mock DEMO-02" => (field,value) is ("name","Harbor test tote") or ("brand","Harbor Demo") or
            ("model","HT-02") or ("category","Bags") or ("description","Mock catalog example of a tote bag."),
        _ => false
    };
}
