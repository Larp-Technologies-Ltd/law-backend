namespace Law.Domain.Validation;

internal static class DomainText
{
    public static string Required(string? value, int maxLength, string fieldName, string parameterName)
    {
        var normalized = value?.Trim();
        if (string.IsNullOrWhiteSpace(normalized))
            throw new ArgumentException($"{fieldName} не может быть пустым.", parameterName);

        if (normalized.Length > maxLength)
            throw new ArgumentException($"{fieldName} не должно превышать {maxLength} символов.", parameterName);

        return normalized;
    }

    public static string? Optional(string? value, int maxLength, string fieldName, string parameterName)
    {
        var normalized = value?.Trim();
        if (string.IsNullOrWhiteSpace(normalized))
            return null;

        if (normalized.Length > maxLength)
            throw new ArgumentException($"{fieldName} не должно превышать {maxLength} символов.", parameterName);

        return normalized;
    }
}
