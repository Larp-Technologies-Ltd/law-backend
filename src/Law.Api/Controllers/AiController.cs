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
    private const string Disclaimer =
        "Ответ носит информационный характер и не является юридической консультацией. Проверяйте актуальность источников.";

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
        if (request.Messages is null || request.Messages.Count == 0)
        {
            ModelState.AddModelError("messages", "Список сообщений не может быть пустым.");
            return ValidationProblem(ModelState);
        }

        if (request.Messages.Any(message => message is null))
        {
            ModelState.AddModelError("messages", "Список сообщений не должен содержать null-элементы.");
            return ValidationProblem(ModelState);
        }

        var userMessage = request.Messages.LastOrDefault(message =>
            string.Equals(message.Role, "user", StringComparison.OrdinalIgnoreCase));

        if (userMessage is null || string.IsNullOrWhiteSpace(userMessage.Content))
        {
            ModelState.AddModelError("messages", "В запросе должно быть непустое сообщение пользователя (role = user).");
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
            request.Messages.Select(message => new AIMessage(message.Role, message.Content)).ToArray(),
            normalizedCountryCode,
            request.Topic,
            request.Model);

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
        var response = new AiAskResponse(
            $"chatcmpl-stub-{Guid.NewGuid():N}",
            "chat.completion",
            createdAt.ToUnixTimeSeconds(),
            string.IsNullOrWhiteSpace(request.Model) ? StubModel : request.Model,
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
            date);

        return Ok(response);
    }
}
