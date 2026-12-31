namespace Law.Domain.Validation;

internal static class DomainText
{
    public static string Required(string? value, int maxLength, string fieldName, string parameterName, bool trim = true)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new ArgumentException($"{fieldName} cannot be empty.", parameterName);
        return CheckLength(trim ? value.Trim() : value, maxLength, fieldName, parameterName);
    }

    public static string? Optional(string? value, int maxLength, string fieldName, string parameterName)
    {
        return string.IsNullOrWhiteSpace(value) ? null : CheckLength(value.Trim(), maxLength, fieldName, parameterName);
    }

    private static string CheckLength(string normalized, int maxLength, string fieldName, string parameterName)
    {
        if (normalized.Length > maxLength)
            throw new ArgumentException($"{fieldName} must not exceed {maxLength} characters.", parameterName);

        return normalized;
    }
}
