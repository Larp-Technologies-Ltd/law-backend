namespace Law.Application.AIGateway;

public sealed record AITokenUsage(int PromptTokens, int CompletionTokens, int TotalTokens);
