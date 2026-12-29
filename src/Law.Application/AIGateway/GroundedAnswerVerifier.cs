using System.Text.Json;
using Law.Application.Library;
using Law.Domain.Entities;
using Law.Domain.ValueObjects;

namespace Law.Application.AIGateway;

public sealed record GroundedClaim(string Text, IReadOnlyList<SourceCitation> Citations);

public sealed record GroundedAnswer(LegalAnswer Answer, IReadOnlyList<GroundedClaim> Claims);

/// <summary>
/// Checks citation provenance, not whether the quotation entails the claim or
/// whether the cited text is current law.
/// </summary>
public static class GroundedAnswerVerifier
{
    public static GroundedAnswer? Verify(string json, IReadOnlyList<RetrievedSource> sources)
    {
        try
        {
            using var document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 16 });
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object ||
                !root.TryGetProperty("claims", out var claimsJson) ||
                claimsJson.ValueKind != JsonValueKind.Array ||
                claimsJson.GetArrayLength() > 6)
                throw InvalidAnswer();

            if (claimsJson.GetArrayLength() == 0)
                return null;

            var catalog = sources.ToDictionary(source => source.Document.Id);
            var claims = new List<GroundedClaim>();
            var citationsByQuote = new Dictionary<(Guid DocumentId, string Quote), SourceCitation>();

            foreach (var item in claimsJson.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object ||
                    !item.TryGetProperty("text", out var textJson) ||
                    textJson.ValueKind != JsonValueKind.String ||
                    textJson.GetString() is not { } rawText ||
                    string.IsNullOrWhiteSpace(rawText) ||
                    rawText.Length > 2048 ||
                    !item.TryGetProperty("evidence", out var evidenceJson) ||
                    evidenceJson.ValueKind != JsonValueKind.Array ||
                    evidenceJson.GetArrayLength() is < 1 or > 3)
                    throw InvalidAnswer();

                var evidence = new List<SourceCitation>();
                foreach (var reference in evidenceJson.EnumerateArray())
                {
                    if (reference.ValueKind != JsonValueKind.Object ||
                        !reference.TryGetProperty("documentId", out var idJson) ||
                        idJson.ValueKind != JsonValueKind.String ||
                        !Guid.TryParse(idJson.GetString(), out var id) ||
                        !catalog.TryGetValue(id, out var source) ||
                        !reference.TryGetProperty("quote", out var quoteJson) ||
                        quoteJson.ValueKind != JsonValueKind.String ||
                        quoteJson.GetString() is not { } rawQuote)
                        throw InvalidAnswer();

                    var quote = rawQuote.Trim();
                    if (quote.Length is < 8 or > SourceCitation.ExcerptMaxLength ||
                        !source.Excerpt.Contains(quote, StringComparison.Ordinal))
                        throw InvalidAnswer();

                    var key = (id, quote);
                    if (!citationsByQuote.TryGetValue(key, out var citation))
                    {
                        citation = SourceCitation.Create(quote, source.Document);
                        citationsByQuote.Add(key, citation);
                    }
                    evidence.Add(citation);
                }
                claims.Add(new GroundedClaim(rawText.Trim(), evidence.AsReadOnly()));
            }

            var answer = LegalAnswer.Create(
                string.Join("\n", claims.Select(claim => claim.Text)),
                citationsByQuote.Values);
            return new GroundedAnswer(answer, claims.AsReadOnly());
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException("AI вернул некорректный ответ с источниками.", exception);
        }
    }

    private static InvalidDataException InvalidAnswer() =>
        new("AI вернул некорректный ответ с источниками.");
}
