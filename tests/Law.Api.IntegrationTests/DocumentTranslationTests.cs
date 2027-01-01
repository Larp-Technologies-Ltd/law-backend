using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Law.Domain.Entities;

namespace Law.Api.IntegrationTests;

public sealed class DocumentTranslationTests(LawApiFixture fixture) : IClassFixture<LawApiFixture>
{
    [Fact]
    public async Task ConstitutionDescription_IsLocalizedWithoutChangingSourceOrUnknownDescriptions()
    {
        await fixture.ResetDatabaseAsync();

        var ukraine = Country.Create("Ukraine", "UA");
        var topic = Topic.Create("Constitutional law");
        const string title = "Конституція України";
        const string content = "Текст Конституції України — первинний текст.";
        const string warning = "uk: украинский. PDF КСУ перечисляет изменения по 3 сентября 2019 года. Актуальность и юридическая сила не проверены. Автоматическое извлечение; сверяйте с первоисточником. SHA-256 текста: " + VerifiedPublication.Sha256;
        const string unknownDescription = "Незнакомое описание, которое не следует переводить.";
        var constitution = LegalDocument.Create(title, ukraine, topic, "Constitution", warning, content);
        var other = LegalDocument.Create("Other document", ukraine, topic, "Law", unknownDescription, "Untouched content");

        await fixture.SeedAsync(db =>
        {
            db.AddRange(constitution, other);
            return Task.CompletedTask;
        });

        foreach (var (language, displayTitle, expectedDescription) in new[]
                 {
                     ("", "Constitution of Ukraine", "legal force have not been verified"),
                     ("?language=uk", title, "юридичну силу не перевірено"),
                     ("?language=ru", "Конституция Украины", "юридическая сила не проверены")
                 })
        {
            var page = await fixture.Client.GetFromJsonAsync<JsonElement>($"/api/documents{language}");
            var item = Assert.Single(page.GetProperty("items").EnumerateArray(),
                item => item.GetProperty("id").GetGuid() == constitution.Id);
            Assert.Contains(expectedDescription, item.GetProperty("description").GetString());
            Assert.Equal(displayTitle, item.GetProperty("displayTitle").GetString());
            Assert.Equal(title, item.GetProperty("title").GetString());

            var detail = await fixture.Client.GetFromJsonAsync<JsonElement>(
                $"/api/documents/{constitution.Id}{language}");
            Assert.Equal(item.GetProperty("description").GetString(), detail.GetProperty("description").GetString());
            Assert.Equal(displayTitle, detail.GetProperty("displayTitle").GetString());
            Assert.Equal(title, detail.GetProperty("title").GetString());
            Assert.Equal(content, detail.GetProperty("content").GetString());
            Assert.EndsWith(VerifiedPublication.Sha256, detail.GetProperty("description").GetString());

            var unknownDetail = await fixture.Client.GetFromJsonAsync<JsonElement>(
                $"/api/documents/{other.Id}{language}");
            Assert.Equal(unknownDescription, unknownDetail.GetProperty("description").GetString());
        }
    }

    [Fact]
    public async Task EmptyDocumentsPageAndInvalidLanguageKeepTheirPublicBehavior()
    {
        await fixture.ResetDatabaseAsync();

        var empty = await fixture.Client.GetFromJsonAsync<JsonElement>("/api/documents");
        Assert.Empty(empty.GetProperty("items").EnumerateArray());
        Assert.Equal(0, empty.GetProperty("total").GetInt32());

        using var invalid = await fixture.Client.GetAsync("/api/documents?language=fr");
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        using var missing = await fixture.Client.GetAsync($"/api/documents/{Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }
}
