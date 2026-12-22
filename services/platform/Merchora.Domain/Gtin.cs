namespace Merchora.Domain;

public static class Gtin
{
    // Validate the complete digit string, weighting the final check digit by one.
    public static bool Valid(string? value)
    {
        if (value?.Length is not (8 or 12 or 13 or 14)) return false;
        var sum = 0;
        for (var i = 0; i < value.Length; i++)
        {
            var digit = value[^(i + 1)];
            if (!char.IsAsciiDigit(digit)) return false;
            sum += (digit - '0') * (i % 2 == 0 ? 1 : 3);
        }
        return sum > 0 && sum % 10 == 0;
    }
}
