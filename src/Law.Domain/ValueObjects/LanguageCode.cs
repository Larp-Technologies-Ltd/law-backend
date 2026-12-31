namespace Law.Domain.ValueObjects;

public static class LanguageCode
{
    public static string Normalize(string? value) => TryNormalize(value)
        ?? throw new ArgumentException("Language code must contain two Latin letters.", nameof(value));

    public static string? TryNormalize(string? value)
    {
        var code = value?.Trim();
        if (code is not { Length: 2 } || !code.All(char.IsAsciiLetter))
            return null;

        return code.ToLowerInvariant();
    }
}
