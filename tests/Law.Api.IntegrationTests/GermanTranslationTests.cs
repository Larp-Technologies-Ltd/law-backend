using System.Text.Json;
using Law.Domain.Entities;

namespace Law.Api.IntegrationTests;

public sealed class GermanTranslationTests(LawApiFixture fixture) : IClassFixture<LawApiFixture>
{
    [Fact]
    public async Task GermanLawTitlesAndDescriptions_AreLocalizedWithoutLosingLimitations()
    {
        await fixture.ResetDatabaseAsync();

        var germany = Country.Create("Germany", "DE");
        var topic = Topic.Create("Cybersecurity");
        const string bsigTitle = "Gesetz über das Bundesamt für Sicherheit in der Informationstechnik und über die Sicherheit in der Informationstechnik von Einrichtungen (BSI-Gesetz – BSIG)";
        const string bdsgTitle = "Bundesdatenschutzgesetz (BDSG)";
        const string bsigDescription = "de: Deutsch. Originalfassung: BGBl. 2025 I Nr. 301 vom 05.12.2025, ausgefertigt am 02.12.2025; in Kraft seit 06.12.2025. Extrahiert aus Artikel 1 der amtlichen Verkündung. Nicht mit späteren Änderungen konsolidiert. Automatische Textextraktion; Zitate mit der amtlichen Quelle abgleichen.";
        const string bdsgDescription = "de: Deutsch. Amtliche konsolidierte Fassung aus Gesetze-im-Internet. Stand laut PDF-Kopf: zuletzt geändert durch Art. 3 G v. 3.7.2026 I Nr. 199. Automatische Textextraktion; Geltung am Stichtag gesondert prüfen. Automatische Textextraktion; Zitate mit der amtlichen Quelle abgleichen.";
        var bsig = LegalDocument.Create(bsigTitle, germany, topic, "Law", bsigDescription, "BSIG text");
        var bdsg = LegalDocument.Create(bdsgTitle, germany, topic, "Law", bdsgDescription, "BDSG text");

        await fixture.SeedAsync(db =>
        {
            db.AddRange(bsig, bdsg);
            return Task.CompletedTask;
        });

        foreach (var (language, expectedBsigTitle, expectedBdsgTitle, bsigChecks, bdsgChecks) in new[]
                 {
                     ("en", "Act on the Federal Office for Information Security and on the Information Security of Entities (BSI Act – BSIG)", "Federal Data Protection Act (BDSG)",
                         new[] { "original version", "not consolidated with later amendments", "verify quotations against the official source" },
                         new[] { "official consolidated version", "verify separately whether it is in force", "verify quotations against the official source" }),
                     ("uk", "Закон про Федеральне відомство з інформаційної безпеки та про інформаційну безпеку установ (Закон BSI — BSIG)", "Федеральний закон про захист даних (BDSG)",
                         new[] { "Первісна редакція", "Не зведено з пізнішими змінами", "звіряйте цитати з офіційним джерелом" },
                         new[] { "Офіційна зведена редакція", "окремо перевірте чинність", "звіряйте цитати з офіційним джерелом" }),
                     ("ru", "Закон о Федеральном ведомстве по информационной безопасности и об информационной безопасности организаций (Закон BSI — BSIG)", "Федеральный закон о защите данных (BDSG)",
                         new[] { "Первоначальная редакция", "Не сведено с последующими изменениями", "сверяйте цитаты с официальным источником" },
                         new[] { "Официальная консолидированная редакция", "отдельно проверьте действие", "сверяйте цитаты с официальным источником" })
                 })
        {
            var page = await fixture.Client.GetFromJsonAsync<JsonElement>($"/api/documents?country=DE&language={language}");
            var items = page!.GetProperty("items").EnumerateArray().ToArray();
            var bsigItem = Assert.Single(items, item => item.GetProperty("id").GetGuid() == bsig.Id);
            var bdsgItem = Assert.Single(items, item => item.GetProperty("id").GetGuid() == bdsg.Id);

            Assert.Equal(expectedBsigTitle, bsigItem.GetProperty("displayTitle").GetString());
            Assert.Equal(expectedBdsgTitle, bdsgItem.GetProperty("displayTitle").GetString());
            foreach (var text in bsigChecks)
                Assert.Contains(text, bsigItem.GetProperty("description").GetString(), StringComparison.OrdinalIgnoreCase);
            foreach (var text in bdsgChecks)
                Assert.Contains(text, bdsgItem.GetProperty("description").GetString(), StringComparison.OrdinalIgnoreCase);
            Assert.Equal(bsigTitle, bsigItem.GetProperty("title").GetString());
            Assert.Equal(bdsgTitle, bdsgItem.GetProperty("title").GetString());
        }
    }
}
