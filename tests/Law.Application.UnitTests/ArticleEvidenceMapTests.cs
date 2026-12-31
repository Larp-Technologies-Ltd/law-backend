using Law.Application.Library;

namespace Law.Application.UnitTests;

public sealed class ArticleEvidenceMapTests
{
    private static readonly Guid AccessLaw = new("030f85ac-f276-5b25-a5e9-0cc752af093c");
    private static readonly Guid Constitution = new("5016fa55-ae52-5334-9a21-b7765e8ed323");
    private static readonly Guid AppealsLaw = new("d04519d4-baa2-52dc-8f7d-423223e0d3d1");
    private static readonly Guid PersonalDataLaw = new("046414ae-617a-538c-98e2-bf0107655827");

    [Fact]
    public void EveryLink_IsTrilingualWithCompleteFields()
    {
        Assert.NotEmpty(ArticleEvidenceMap.All);
        foreach (var group in ArticleEvidenceMap.All.GroupBy(link => (link.Slug, link.DocumentId, link.Excerpt)))
        {
            Assert.Equal(new[] { "en", "ru", "uk" },
                group.Select(link => link.Language).Order(StringComparer.Ordinal));
            foreach (var link in group)
            {
                Assert.False(string.IsNullOrWhiteSpace(link.Slug));
                Assert.False(string.IsNullOrWhiteSpace(link.Claim));
                Assert.False(string.IsNullOrWhiteSpace(link.Excerpt));
                Assert.False(string.IsNullOrWhiteSpace(link.SourceReference));
                Assert.NotEqual(Guid.Empty, link.DocumentId);
            }
        }
    }

    [Fact]
    public void AllLinks_UseKnownDocumentsAndEachDocumentIsReferenced()
    {
        Guid[] known = [AccessLaw, Constitution, AppealsLaw, PersonalDataLaw];
        Assert.All(ArticleEvidenceMap.All, link => Assert.Contains(link.DocumentId, known));
        Assert.Equal(known.Length,
            ArticleEvidenceMap.All.Select(link => link.DocumentId).Distinct().Count());
    }

    [Fact]
    public void Links_AreNotDuplicated()
    {
        Assert.Equal(ArticleEvidenceMap.All.Count,
            ArticleEvidenceMap.All
                .Select(link => (link.Slug, link.Language, link.DocumentId, link.Excerpt))
                .Distinct().Count());
    }

    [Fact]
    public void AllLinks_ReferenceAnArticleSection()
    {
        Assert.All(ArticleEvidenceMap.All, link =>
            Assert.StartsWith("ст. ", link.SourceReference, StringComparison.Ordinal));
    }
}
