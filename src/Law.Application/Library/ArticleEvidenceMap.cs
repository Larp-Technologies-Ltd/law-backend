namespace Law.Application.Library;

public sealed record ArticleEvidenceLink(
    string Slug,
    string Language,
    string Claim,
    Guid DocumentId,
    string Excerpt,
    string SourceReference);

public static class ArticleEvidenceMap
{
    private static readonly Guid AccessLaw = new("030f85ac-f276-5b25-a5e9-0cc752af093c");
    private static readonly Guid Constitution = new("5016fa55-ae52-5334-9a21-b7765e8ed323");

    private const string Restrictions =
        "2. Обмеження доступу до інформації здійснюється відповідно до закону при дотриманні сукупності таких вимог:\n\n" +
        "1) виключно в інтересах національної безпеки, територіальної цілісності або громадського порядку з метою запобігання заворушенням чи кримінальним правопорушенням, для охорони здоров'я населення, для захисту репутації або прав інших людей, для запобігання розголошенню інформації, одержаної конфіденційно, або для підтримання авторитету і неупередженості правосуддя;\n\n" +
        "(пункт 1 частини другої статті 6 із змінами, внесеними\n" +
        "\u00a0згідно із Законом України від 17.06.2020 р. N 720-IX)\n\n" +
        "2) розголошення інформації може завдати істотної шкоди цим інтересам;\n\n" +
        "3) шкода від оприлюднення такої інформації переважає суспільний інтерес в її отриманні.";

    private const string Appeal =
        "1. Рішення, дії чи бездіяльність розпорядників інформації можуть бути оскаржені до керівника розпорядника, вищого органу або суду.";

    private const string Request =
        "1. Запит на інформацію - це прохання особи до розпорядника інформації надати публічну інформацію, що знаходиться у його володінні.";

    private const string Expression =
        "Стаття 34. Кожному гарантується право на свободу думки і\n" +
        "слова, на вільне вираження своїх поглядів і переконань.\n" +
        "Кожен має право вільно збирати, зберігати, використовувати і\n" +
        "поширювати інформацію усно, письмово або в інший спосіб – на\n" +
        "свій вибір.";

    private const string Testimony =
        "Стаття 63. Особа не несе відповідальності за відмову давати\n" +
        "показання або пояснення щодо себе, членів сім'ї чи близьких\n" +
        "родичів, коло яких визначається законом.";

    private const string MartialLaw =
        "В умовах воєнного або надзвичайного стану можуть\n" +
        "встановлюватися окремі обмеження прав і свобод із зазначенням\n" +
        "строку дії цих обмежень. Не можуть бути обмежені права і\n" +
        "свободи, передбачені статтями 24, 25, 27, 28, 29, 40, 47, 51, 52, 55,\n" +
        "56, 57, 58, 59, 60, 61, 62, 63 цієї Конституції.";

    private const string JudicialAppeal =
        "Кожному гарантується право на оскарження в суді рішень, дій\n" +
        "чи бездіяльності органів державної влади, органів місцевого\n" +
        "самоврядування, посадових і службових осіб.";

    public static IReadOnlyList<ArticleEvidenceLink> All { get; } =
    [
        .. Links("access-restrictions", AccessLaw, Restrictions, "ст. 6, ч. 2",
            uk: "За статтею 6 розпорядник має одночасно визначити захищений законом інтерес, пояснити істотну шкоду від розголошення та показати, що ця шкода переважає суспільний інтерес в отриманні інформації.",
            ru: "По статье 6 держатель информации должен назвать защищаемый законом интерес, объяснить, какой существенный вред причинит раскрытие, и показать, что этот вред перевешивает общественный интерес в получении сведений.",
            en: "Article 6 sets a three-part test: the authority must identify an interest protected by law, explain the substantial harm disclosure would cause, and show that the harm outweighs the public interest in disclosure."),
        .. Links("appeal-information-refusal", AccessLaw, Appeal, "ст. 23, ч. 1",
            uk: "Стаття 23 дозволяє оскаржити рішення, дії чи бездіяльність керівнику розпорядника, вищому органу або до суду.",
            ru: "По статье 23 решение, действие или бездействие можно обжаловать руководителю держателя информации, вышестоящему органу или в суд.",
            en: "Article 23 allows you to challenge a decision, action or failure to act before the head of the information holder, a higher authority or a court."),
        .. Links("appeal-information-refusal", Constitution, JudicialAppeal, "ст. 55, ч. 2",
            uk: "Стаття 55 Конституції гарантує судове оскарження рішень, дій чи бездіяльності органів та посадових осіб; стаття 23 закону про доступ прямо дозволяє оскаржити рішення, дії чи бездіяльність розпорядника інформації.",
            ru: "Статья 55 Конституции гарантирует судебное обжалование решений, действий или бездействия органов и должностных лиц; статья 23 закона о доступе прямо разрешает обжаловать решения, действия или бездействие держателя информации.",
            en: "Article 55 of the Constitution guarantees judicial review of decisions, actions or inaction by public bodies and officials; Article 23 of the access law expressly permits challenges to an information holder’s decisions, actions or inaction."),
        .. Links("information-request-or-citizen-appeal", AccessLaw, Request, "ст. 19, ч. 1",
            uk: "Якщо потрібен уже наявний документ або відомості, якими володіє розпорядник, сформулюйте запит на публічну інформацію.",
            ru: "Если нужен уже существующий документ или сведения, которыми располагает держатель информации, подайте запрос публичной информации.",
            en: "If you need an existing document or information held by a public-information holder, make a public information request."),
        .. Links("freedom-of-expression", Constitution, Expression, "ст. 34, ч. 1–2",
            uk: "Стаття 34 Конституції захищає свободу думки і слова та право поширювати інформацію.",
            ru: "Статья 34 Конституции защищает свободу слова и право распространять информацию.",
            en: "Article 34 of the Constitution protects freedom of speech and the right to share information."),
        .. Links("freedom-of-expression", AccessLaw, Restrictions, "ст. 6, ч. 2",
            uk: "Стаття 34 Конституції допускає законні обмеження для захисту прав інших людей; стаття 6 закону про доступ вимагає, щоб істотна шкода від оприлюднення переважала суспільний інтерес в отриманні інформації.",
            ru: "Статья 34 Конституции допускает установленные законом ограничения для защиты прав других людей; статья 6 закона о доступе требует, чтобы существенный вред от обнародования перевешивал общественный интерес в получении информации.",
            en: "Article 34 of the Constitution allows lawful restrictions to protect others’ rights; Article 6 of the access law requires the substantial harm from disclosure to outweigh the public interest in receiving the information."),
        .. Links("witness-and-self-incrimination", Constitution, Testimony, "ст. 63, ч. 1",
            uk: "За статтею 63 Конституції людина не відповідає за відмову давати показання чи пояснення щодо себе, членів сім’ї та близьких родичів.",
            ru: "Статья 63 Конституции освобождает от ответственности за отказ давать показания или объяснения о себе, членах семьи и близких родственниках.",
            en: "Article 63 of the Constitution protects a person from liability for refusing to testify or explain matters about themselves, family members or close relatives."),
        .. Links("martial-law-rights-limits", Constitution, MartialLaw, "ст. 64, ч. 2",
            uk: "Стаття 64 Конституції передбачає, що окремі права можуть обмежуватися на визначений строк із зазначенням строку дії обмежень; водночас перелічені в ній права не підлягають обмеженню.",
            ru: "Статья 64 Конституции допускает ограничение отдельных прав на определённый срок с указанием срока действия ограничений; перечисленные в ней права ограничивать нельзя.",
            en: "Article 64 of the Constitution allows certain rights to be restricted for a specified period, while rights listed there may not be restricted.")
    ];

    private static ArticleEvidenceLink[] Links(
        string slug, Guid documentId, string excerpt, string sourceReference, string uk, string ru, string en) =>
    [
        new(slug, "uk", uk, documentId, excerpt, sourceReference),
        new(slug, "ru", ru, documentId, excerpt, sourceReference),
        new(slug, "en", en, documentId, excerpt, sourceReference)
    ];
}
