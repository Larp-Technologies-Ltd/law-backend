using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Law.Api.Contracts;
using Law.Api.Middleware;
using Law.Application.AIGateway;
using Law.Application.Chats;
using Law.Application.Library;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Law.Api.Controllers;

public sealed record NewChat(string? Title);
public sealed record ChatQuestion(string? Question, string? Country = null, Guid? Topic = null,
    string? InterfaceLanguage = null, bool IncludeHistory = false);

[ApiController, Authorize(Policy = "chat-owner"), Route("api/chats")]
public sealed class ChatsController(ChatService chats, AIService ai, TimeProvider clock,
    [FromKeyedServices("ai")] SemaphoreSlim slots) : ControllerBase
{
    private string Owner => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(
        User.FindFirst("iss")!.Value + "\0" + User.FindFirst("sub")!.Value)));

    [HttpPost(Name = "CreatePrivateChat")]
    [ProducesResponseType<ChatSummary>(201)]
    public async Task<ActionResult<ChatSummary>> Create(NewChat request, CancellationToken ct)
    {
        var title = request.Title?.Trim();
        if (title is not { Length: > 0 and <= 128 } || title.Any(char.IsControl))
            return BadRequest(new ApiError(Request.Preferred().Pick("Title must contain 1–128 printable characters.",
                "Назва має містити від 1 до 128 друкованих символів.", "Название должно содержать от 1 до 128 печатных символов."), 400));
        var chat = await chats.CreateAsync(Owner, title, ct);
        return CreatedAtAction(nameof(Read), new { id = chat.Id }, chat);
    }

    [HttpGet(Name = "ListPrivateChats")]
    public async Task<ActionResult<IReadOnlyList<ChatSummary>>> List(
        int page = 1, int pageSize = 20, CancellationToken ct = default)
    {
        if (Pagination.TryCreate(page, pageSize, out var p) is { } error)
            return BadRequest(error.ToApiError(Request.Preferred()));
        return Ok(await chats.ListAsync(Owner, p!, ct));
    }

    [HttpGet("{id:guid}", Name = "ReadPrivateChat")]
    public async Task<ActionResult<ChatDetail>> Read(Guid id, int page = 1, int pageSize = 20,
        CancellationToken ct = default)
    {
        if (Pagination.TryCreate(page, pageSize, out var p) is { } error)
            return BadRequest(error.ToApiError(Request.Preferred()));
        var chat = await chats.ReadAsync(Owner, id, p!, ct);
        return chat is null ? NotFound() : Ok(chat);
    }

    [HttpDelete("{id:guid}", Name = "DeletePrivateChat")]
    [ProducesResponseType(204)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct) =>
        await chats.DeleteAsync(Owner, id, ct) ? NoContent() : NotFound();

    [HttpPost("{id:guid}/ask", Name = "AskInPrivateChat"), RequireAiKey, EnableRateLimiting("ai")]
    [ProducesResponseType<AiAskResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiError>(StatusCodes.Status504GatewayTimeout)]
    public async Task<ActionResult<AiAskResponse>> Ask(Guid id, ChatQuestion request, CancellationToken ct)
    {
        var language = AIRequest.NormalizeInterfaceLanguage(request.InterfaceLanguage) ?? Request.Preferred();
        Request.SetInterfaceLanguage(language);
        var owner = Owner;
        var chat = await chats.GetAsync(owner, id, ct);
        if (chat is null)
            return NotFound();
        if (chat.AgentId != chats.Agent.Id)
            return Conflict(new ApiError(language.Pick("Agent version changed. Start a new chat.",
                "Версія агента змінилася. Створіть новий чат.", "Версия агента изменилась. Создайте новый чат."), 409));
        var question = request.Question ?? "";
        if (question.Contains('\0'))
            return BadRequest(new ApiError(language.Pick("Invalid question.", "Некоректне питання.", "Некорректный вопрос."), 400));
        var messages = await chats.MessagesAsync(owner, chat, question, request.IncludeHistory, ct);
        if (AIRequest.TryCreate(messages, request.Country, request.Topic, chats.Agent.Model,
            request.InterfaceLanguage ?? language, out var input) is { } failure)
            return BadRequest(failure.ToApiError(language));

        if (!await slots.WaitAsync(0, ct))
            return StatusCode(429, new ApiError(language.Pick("AI is busy.", "AI зайнятий.", "AI занят."), 429));
        try
        {
            var result = await ai.AskAsync(input!, ct);
            if (result is null)
                return NotFound(new ApiError(AiResponseMapper.NoDocuments(language), 404));
            var response = AiResponseMapper.Map(result, input!, clock.GetUtcNow());
            var snapshot = JsonSerializer.Serialize(response, JsonSerializerOptions.Web);
            if (!await chats.AppendAsync(owner, chat, question, response.Choices[0].Message.Content, snapshot, ct))
                return Conflict(new ApiError(language.Pick("Chat changed. Reload before retrying.",
                    "Чат змінився. Оновіть сторінку.", "Чат изменился. Обновите страницу."), 409));
            return Ok(response);
        }
        finally
        {
            slots.Release();
        }
    }
}
