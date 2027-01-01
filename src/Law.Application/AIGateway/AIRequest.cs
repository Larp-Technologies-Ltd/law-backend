using Law.Application.Library;
using Law.Application.Validation;

namespace Law.Application.AIGateway;

public sealed record AIMessage(string Role, string Content);

/// <summary>A validated, normalized snapshot independent of the HTTP transport.</summary>
public sealed record AIRequest
{
    public const int MaxMessages = 100;
    public const int MaxMessageContentLength = 32768;
    public const int MaxTotalContentLength = 32768;
    public const int MaxModelLength = 128;
    public const string DefaultModel = "stub";

    public IReadOnlyList<AIMessage> Messages { get; }
    public DocumentFilter Filter { get; }
    public string Model { get; }
    public string? InterfaceLanguage { get; }

    private AIRequest(IReadOnlyList<AIMessage> messages, DocumentFilter filter, string model, string? interfaceLanguage)
    {
        Messages = messages;
        Filter = filter;
        Model = model;
        InterfaceLanguage = interfaceLanguage;
    }

    public static AIRequest Create(
        IReadOnlyList<AIMessage?>? messages,
        string? country = null,
        Guid? topic = null,
        string? model = null,
        string? interfaceLanguage = null)
        => TryCreate(messages, country, topic, model, interfaceLanguage, out var request) is { } failure
            ? throw failure.ToException() : request!;

    public static ValidationFailure? TryCreate(
        IReadOnlyList<AIMessage?>? messages,
        string? country,
        Guid? topic,
        string? model,
        string? interfaceLanguage,
        out AIRequest? request)
    {
        request = null;
        if (messages is not { Count: > 0 })
            return new("messages", ValidationError.MessagesRequired);
        if (messages.Count > MaxMessages)
            return new("messages", ValidationError.MessageCount, MaxMessages);

        var normalized = new AIMessage[messages.Count];
        var totalContentLength = 0;
        for (var index = 0; index < messages.Count; index++)
        {
            var message = messages[index];
            if (message is null)
                return new("messages", ValidationError.NullMessage);

            var role = message.Role?.Trim().ToLowerInvariant();
            if (role is not ("system" or "user" or "assistant" or "tool" or "developer"))
                return new("messages", ValidationError.Role);
            if (string.IsNullOrWhiteSpace(message.Content))
                return new("messages", ValidationError.ContentRequired);
            if (message.Content.Length > MaxMessageContentLength)
                return new("messages", ValidationError.ContentLength, MaxMessageContentLength);

            totalContentLength += message.Content.Length;
            if (totalContentLength > MaxTotalContentLength)
                return new("messages", ValidationError.TotalLength, MaxTotalContentLength);

            normalized[index] = new AIMessage(role, message.Content);
        }

        if (!normalized.Any(message => message.Role == "user"))
            return new("messages", ValidationError.UserRequired);

        var normalizedModel = string.IsNullOrWhiteSpace(model) ? DefaultModel : model.Trim();
        if (normalizedModel.Length > MaxModelLength)
            return new("model", ValidationError.ModelLength, MaxModelLength);
        if (!IsModelName(normalizedModel))
            return new("model", ValidationError.ModelFormat);

        var language = NormalizeInterfaceLanguage(interfaceLanguage);
        if (interfaceLanguage is not null && language is null)
            return new("interfaceLanguage", ValidationError.SupportedLanguage);

        if (DocumentFilter.TryCreate(country, topic, out var filter) is { } failure)
            return failure;
        request = new AIRequest(Array.AsReadOnly(normalized), filter!, normalizedModel, language ?? "en");
        return null;
    }

    public static string? NormalizeInterfaceLanguage(string? value)
    {
        var tag = value?.Trim();
        if (string.IsNullOrEmpty(tag) || tag.Length > 35)
            return null;

        var parts = tag.Split('-');
        if (parts.Any(part => part.Length is < 1 or > 8 || !part.All(char.IsAsciiLetterOrDigit)))
            return null;

        var language = parts[0].ToLowerInvariant();
        return language is "uk" or "ru" or "en" ? language : null;
    }

    // Provider model identifiers such as nvidia/nemotron-3.5-lightning-30b-a3b:
    // letters, digits and . _ / - : , starting with a letter or digit.
    private static bool IsModelName(string value)
    {
        if (!char.IsAsciiLetterOrDigit(value[0]))
            return false;
        return value.All(character =>
            char.IsAsciiLetterOrDigit(character) || character is '.' or '_' or '/' or '-' or ':');
    }
}
