namespace Law.Application.Validation;

/// <summary>An invalid application request, with a field name suitable for API clients.</summary>
public sealed class RequestValidationException(string field, string message) : Exception(message)
{
    public string Field { get; } = field;
}
