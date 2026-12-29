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

    private AIRequest(IReadOnlyList<AIMessage> messages, DocumentFilter filter, string model)
    {
        Messages = messages;
        Filter = filter;
        Model = model;
    }

    public static AIRequest Create(
        IReadOnlyList<AIMessage?>? messages,
        string? country = null,
        Guid? topic = null,
        string? model = null)
    {
        if (messages is null || messages.Count == 0)
            throw new RequestValidationException("messages", "Список сообщений не может быть пустым.");

        if (messages.Count > MaxMessages)
            throw new RequestValidationException("messages", $"Список сообщений не должен содержать больше {MaxMessages} элементов.");

        var normalized = new AIMessage[messages.Count];
        var totalContentLength = 0;
        for (var index = 0; index < messages.Count; index++)
        {
            var message = messages[index];
            if (message is null)
                throw new RequestValidationException("messages", "Список сообщений не должен содержать null-элементы.");

            var role = message.Role?.Trim().ToLowerInvariant();
            if (role is not ("system" or "user" or "assistant" or "tool" or "developer"))
                throw new RequestValidationException("messages", "Роль сообщения должна быть одной из: system, user, assistant, tool, developer.");

            if (string.IsNullOrWhiteSpace(message.Content))
                throw new RequestValidationException("messages", "Содержимое сообщения не может быть пустым.");

            if (message.Content.Length > MaxMessageContentLength)
                throw new RequestValidationException("messages", $"Содержимое сообщения не должно превышать {MaxMessageContentLength} символов.");

            totalContentLength += message.Content.Length;
            if (totalContentLength > MaxTotalContentLength)
                throw new RequestValidationException("messages", $"Общий размер сообщений не должен превышать {MaxTotalContentLength} символов.");

            normalized[index] = new AIMessage(role, message.Content);
        }

        if (!normalized.Any(message => message.Role == "user"))
            throw new RequestValidationException("messages", "В запросе должно быть сообщение пользователя (role = user).");

        var normalizedModel = string.IsNullOrWhiteSpace(model) ? DefaultModel : model.Trim();
        if (normalizedModel.Length > MaxModelLength)
            throw new RequestValidationException("model", $"Название модели не должно превышать {MaxModelLength} символов.");

        return new AIRequest(Array.AsReadOnly(normalized), DocumentFilter.Create(country, topic), normalizedModel);
    }
}
