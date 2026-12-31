using Law.Domain.Entities;

namespace Law.Application.Library;

public sealed record OfficialReference(string Publisher, string Title, string Url);

public static class UkrainianSources
{
    private static OfficialReference Act(string title, string id) =>
        new("Верховна Рада України", title, $"https://zakon.rada.gov.ua/laws/show/{id}#Text");

    // Reviewed publication links. A link alone does not authenticate imported text.
    public static IReadOnlyList<OfficialReference> All { get; } = Array.AsReadOnly<OfficialReference>(
    [
        new("Конституційний Суд України", "Конституція України (історична публікація)", VerifiedPublication.Url),
        new("Міністерство юстиції України", "Про доступ до публічної інформації (DOCX)", VerifiedPublication.InformationLawUrl),
        Act("Конституція України", "254%D0%BA/96-%D0%B2%D1%80"),
        Act("Про доступ до публічної інформації", "2939-17"),
        Act("Про звернення громадян", "393/96-%D0%B2%D1%80"),
        Act("Про захист персональних даних", "2297-17"),
        Act("Про безоплатну правничу допомогу", "3460-17"),
        Act("Кодекс законів про працю України", "322-08"),
        Act("Про відпустки", "504/96-%D0%B2%D1%80"),
        Act("Про оплату праці", "108/95-%D0%B2%D1%80"),
        Act("Про захист прав споживачів", "1023-12"),
        Act("Про захист прав споживачів", "3153-20"),
        Act("Кримінальний процесуальний кодекс України", "4651-17"),
        Act("Кодекс України про адміністративні правопорушення (статті 213–330)", "80732-10"),
        Act("Сімейний кодекс України", "2947-14"),
        Act("Про правовий режим воєнного стану", "389-19"),
        Act("Про організацію трудових відносин в умовах воєнного стану", "2136-20")
    ]);
}
