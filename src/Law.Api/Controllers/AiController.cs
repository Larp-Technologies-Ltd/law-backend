using Law.Api.Contracts;
using Law.Application.AIGateway;
using Law.Domain.ValueObjects;
using Microsoft.AspNetCore.Mvc;

namespace Law.Api.Controllers;

[ApiController]
[Route("api/ai")]
public sealed class AiController : ControllerBase
{
    private const string StubModel = "stub";
    private const string LocalSourceType = "наша база";
    private const int MaxMessages = 100;
    private const int MaxMessageContentLength = 32768;
    private const int MaxModelLength = 128;

    private const string Disclaimer =
        "Ответ носит информационный характер и не является юридической консультацией. Проверяйте актуальность источников.";

    private static readonly HashSet<string> AllowedRoles = new(StringComparer.OrdinalIgnoreCase)
    {
        "system",
        "user",
        "assistant",
        "tool",
        "developer"
    };

    private readonly IAIGateway _aiGateway;

    public AiController(IAIGateway aiGateway)
    {
        _aiGateway = aiGateway ?? throw new ArgumentNullException(nameof(aiGateway));
    }

    [HttpPost("ask")]
    public async Task<ActionResult<AiAskResponse>> Ask(
        [FromBody] AiAskRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request is null)
        {
            ModelState.AddModelError(string.Empty, "Тело запроса обязательно.");
            return ValidationProblem(ModelState);
        }

        if (request.Messages is null || request.Messages.Count == 0)
        {
            ModelState.AddModelError("messages", "Список сообщений не может быть пустым.");
            return ValidationProblem(ModelState);
        }

        if (request.Messages.Count > MaxMessages)
        {
            ModelState.AddModelError("messages", $"Список сообщений не должен содержать больше {MaxMessages} элементов.");
            return ValidationProblem(ModelState);
        }

        foreach (var message in request.Messages)
        {
            if (message is null)
            {
                ModelState.AddModelError("messages", "Список сообщений не должен содержать null-элементы.");
                return ValidationProblem(ModelState);
            }

            if (string.IsNullOrWhiteSpace(message.Role) || !AllowedRoles.Contains(message.Role.Trim()))
            {
                ModelState.AddModelError("messages", "Роль сообщения должна быть одной из: system, user, assistant, tool, developer.");
                return ValidationProblem(ModelState);
            }

            if (string.IsNullOrWhiteSpace(message.Content))
            {
                ModelState.AddModelError("messages", "Содержимое сообщения не может быть пустым.");
                return ValidationProblem(ModelState);
            }

            if (message.Content.Length > MaxMessageContentLength)
            {
                ModelState.AddModelError("messages", $"Содержимое сообщения не должно превышать {MaxMessageContentLength} символов.");
                return ValidationProblem(ModelState);
            }
        }

        var userMessage = request.Messages.LastOrDefault(message =>
            string.Equals(message.Role.Trim(), "user", StringComparison.OrdinalIgnoreCase));

        if (userMessage is null)
        {
            ModelState.AddModelError("messages", "В запросе должно быть сообщение пользователя (role = user).");
            return ValidationProblem(ModelState);
        }

        var model = string.IsNullOrWhiteSpace(request.Model) ? StubModel : request.Model.Trim();

        if (model.Length > MaxModelLength)
        {
            ModelState.AddModelError("model", $"Название модели не должно превышать {MaxModelLength} символов.");
            return ValidationProblem(ModelState);
        }

        string? normalizedCountryCode = null;

        if (!string.IsNullOrWhiteSpace(request.Country))
        {
            try
            {
                normalizedCountryCode = CountryCode.Create(request.Country).Value;
            }
            catch (ArgumentException exception)
            {
                ModelState.AddModelError("country", exception.Message);
                return ValidationProblem(ModelState);
            }
        }

        var aiRequest = new AIRequest(
            request.Messages.Select(message => new AIMessage(message.Role.Trim(), message.Content)).ToArray(),
            normalizedCountryCode,
            request.Topic,
            model);

        var answer = await _aiGateway.AskAsync(aiRequest, cancellationToken);

        if (answer is null)
        {
            return Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Ответ без источников невозможен",
                detail: "В базе не найдено документов, подходящих под запрос и фильтры.");
        }

        var createdAt = DateTimeOffset.UtcNow;
        var date = DateOnly.FromDateTime(createdAt.UtcDateTime);
        var promptTokens = request.Messages.Sum(message => EstimateTokens(message.Content));
        var completionTokens = EstimateTokens(answer.Text);
        var response = new AiAskResponse(
            $"chatcmpl-stub-{Guid.NewGuid():N}",
            "chat.completion",
            createdAt.ToUnixTimeSeconds(),
            model,
            new[]
            {
                new AiChoiceDto(
                    0,
                    new AiResponseMessageDto("assistant", answer.Text),
                    "stop")
            },
            answer.Citations
                .Select(citation => new AiSourceDto(
                    citation.Id,
                    citation.LegalDocumentId,
                    citation.LegalDocument.Title.Value,
                    citation.Excerpt,
                    LocalSourceType,
                    citation.LegalDocument.AdoptedAt))
                .ToArray(),
            Disclaimer,
            date,
            new AiUsageDto(promptTokens, completionTokens, promptTokens + completionTokens));

        return Ok(response);
    }

    private static int EstimateTokens(string text)
    {
        return Math.Max(1, (int)Math.Ceiling(text.Length / 4.0));
    }
}
