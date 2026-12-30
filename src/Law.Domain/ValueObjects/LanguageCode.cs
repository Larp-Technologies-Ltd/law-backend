namespace Law.Domain.ValueObjects;

public static class LanguageCode
{
    public static string Normalize(string? value)
    {
        var code = value?.Trim();
        if (code is not { Length: 2 } || !code.All(char.IsAsciiLetter))
            throw new ArgumentException("Код языка должен состоять из двух латинских букв.", nameof(value));

        return code.ToLowerInvariant();
    }
}
