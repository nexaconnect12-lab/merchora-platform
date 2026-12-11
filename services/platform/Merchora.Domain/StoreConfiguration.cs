namespace Merchora.Domain;

public sealed record StoreConfigurationInput(string Description, string BusinessCountry, string DefaultCurrency,
    string PreferredLanguage, string DeliveryPolicy, string ReturnPolicy, string CancellationPolicy)
{
    // Explicit initial application support, not a claim that these are all valid international codes.
    public const string Countries = "SG MY TH ID PH VN AU GB JP US CN HK";
    public const string Currencies = "SGD MYR THB IDR PHP VND AUD GBP JPY USD EUR CNY HKD";
    public const string Languages = "en ms th id fil vi zh ja";
    public static bool TryCreate(string? description, string? country, string? currency, string? language,
        string? delivery, string? returns, string? cancellation, out StoreConfigurationInput input)
    {
        input = null!;
        var c = country?.Trim().ToUpperInvariant() ?? "";
        var money = currency?.Trim().ToUpperInvariant() ?? "";
        var lang = language?.Trim().ToLowerInvariant() ?? "";
        if (country?.Length > 2 || currency?.Length > 3 || language?.Length > 3 ||
            !Countries.Split(' ').Contains(c) || !Currencies.Split(' ').Contains(money) || !Languages.Split(' ').Contains(lang) ||
            !Text(description, 2000, out var text) || !Text(delivery, 4000, out var d) ||
            !Text(returns, 4000, out var r) || !Text(cancellation, 4000, out var cancel)) return false;
        input = new(text, c, money, lang, d, r, cancel); return true;
    }
    private static bool Text(string? raw, int max, out string text)
    {
        text = "";
        if (raw == null) return true; // Full replacement: omitted/null optional text clears it.
        if (raw.Length > max || raw.Any(c => char.IsControl(c) && c is not ('\n' or '\r' or '\t'))) return false;
        text = raw.Replace("\r\n", "\n").Replace('\r', '\n').Trim(); return true;
    }
}

public sealed class StoreConfiguration
{
    public Guid TenantId { get; set; }
    public Guid StoreId { get; set; }
    public string Description { get; set; } = "";
    public string BusinessCountry { get; set; } = "";
    public string DefaultCurrency { get; set; } = "";
    public string PreferredLanguage { get; set; } = "";
    public string DeliveryPolicy { get; set; } = "";
    public string ReturnPolicy { get; set; } = "";
    public string CancellationPolicy { get; set; } = "";
    public long Revision { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
