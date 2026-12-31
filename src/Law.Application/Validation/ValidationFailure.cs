namespace Law.Application.Validation;

public sealed record ValidationFailure(string Field, ValidationError Error, int? Limit = null)
{
    public RequestValidationException ToException() => new(Field, Error, Limit);
}
