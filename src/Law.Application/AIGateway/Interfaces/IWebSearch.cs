namespace Law.Application.AIGateway;

public interface IWebSearch
{
    Task<IReadOnlyList<WebReference>> SearchAsync(
        string query, string language, CancellationToken cancellationToken);
}
