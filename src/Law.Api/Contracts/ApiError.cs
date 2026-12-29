namespace Law.Api.Contracts;

public sealed record ApiError(string Message, int StatusCode);
