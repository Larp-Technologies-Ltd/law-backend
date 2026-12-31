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
    private static readonly Guid AppealsLaw = new("d04519d4-baa2-52dc-8f7d-423223e0d3d1");
    private static readonly Guid PersonalDataLaw = new("046414ae-617a-538c-98e2-bf0107655827");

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

    private const string PetitionTerms =
        "Під зверненнями громадян слід розуміти викладені в письмовій або усній формі пропозиції (зауваження), заяви (клопотання) і скарги.";

    private const string PetitionAddressee =
        "Звернення адресуються органам державної влади і органам місцевого самоврядування, підприємствам, установам, організаціям незалежно від форми власності, об'єднанням громадян або посадовим особам, до повноважень яких належить вирішення порушених у зверненнях питань.";

    private const string PetitionDeadline =
        "Звернення розглядаються і вирішуються у термін не більше одного місяця від дня їх надходження, а ті, які не потребують додаткового вивчення, - невідкладно, але не пізніше п'ятнадцяти днів від дня їх отримання.";

    private const string ConsentDefinition =
        "згода суб'єкта персональних даних - добровільне волевиявлення фізичної особи (за умови її поінформованості) щодо надання дозволу на обробку її персональних даних відповідно до сформульованої мети їх обробки, висловлене у письмовій формі або у формі, що дає змогу зробити висновок про надання згоди.";

    private const string ConsentWithdrawal =
        "11) відкликати згоду на обробку персональних даних;";

    private const string CorrectionDemand =
        "6) пред'являти вмотивовану вимогу щодо зміни або знищення своїх персональних даних будь-яким володільцем та розпорядником персональних даних, якщо ці дані обробляються незаконно чи є недостовірними;";

    private const string CorrectionProcedure =
        "Володільці чи розпорядники персональних даних зобов'язані вносити зміни до персональних даних на підставі вмотивованої письмової вимоги суб'єкта персональних даних.";

    private const string DataProtectionDuty =
        "Володільці, розпорядники персональних даних та треті особи зобов'язані забезпечити захист цих даних від випадкових втрати або знищення, від незаконної обробки, у тому числі незаконного знищення чи доступу до персональних даних.";

    private const string ComplaintRight =
        "8) звертатися із скаргами на обробку своїх персональних даних до Уповноваженого або до суду;";

    private const string AccessRights =
        "2) отримувати інформацію про умови надання доступу до персональних даних, зокрема інформацію про третіх осіб, яким передаються його персональні дані;\n{Пункт 2 частини другої статті 8 із змінами, внесеними згідно із Законом № 5491-VI від 20.11.2012}\n3) на доступ до своїх персональних даних;";

    private const string FreeAccess =
        "Доступ суб'єкта персональних даних до даних про себе здійснюється безоплатно.";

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
            en: "Article 64 of the Constitution allows certain rights to be restricted for a specified period, while rights listed there may not be restricted."),
        // --- New links: laws imported from the Rada open-data API ---
        .. Links("citizen-petition-right", AppealsLaw, PetitionTerms, "ст. 3",
            uk: "Закон розрізняє пропозиції, заяви та скарги.",
            ru: "Закон различает предложения, заявления и жалобы.",
            en: "The law distinguishes suggestions, applications and complaints."),
        .. Links("citizen-petition-right", AppealsLaw, PetitionDeadline, "ст. 20",
            uk: "За статтею 20 загальний строк розгляду — не більше місяця, а звернення без потреби в додатковому вивченні розглядають невідкладно, не пізніше 15 днів.",
            ru: "По статье 20 общий срок рассмотрения — не более месяца. Вопросы, не требующие дополнительного изучения, рассматривают безотлагательно, не позднее 15 дней.",
            en: "Article 20 sets a general one-month limit; matters requiring no further review are handled promptly and within 15 days."),
        .. Links("information-request-or-citizen-appeal", AppealsLaw, PetitionAddressee, "ст. 5",
            uk: "Якщо ж ви просите орган перевірити обставини, розглянути проблему чи вчинити дію в межах повноважень, подайте звернення.",
            ru: "Если вы просите орган проверить обстоятельства, рассмотреть проблему или принять меры в пределах его полномочий, подайте обращение.",
            en: "If you want an authority to investigate circumstances, consider a problem or take action within its powers, submit an appeal."),
        .. Links("consent-personal-data", PersonalDataLaw, ConsentDefinition, "ст. 2",
            uk: "Згода за статтею 2 — добровільне й поінформоване волевиявлення щодо визначеної мети.",
            ru: "По статье 2 согласие — добровольное и информированное волеизъявление для определённой цели.",
            en: "Under Article 2, consent is a voluntary and informed indication of agreement for a specified purpose."),
        .. Links("consent-personal-data", PersonalDataLaw, ConsentWithdrawal, "ст. 8, ч. 2, п. 11",
            uk: "Стаття 8 передбачає право її відкликати.",
            ru: "Статья 8 предусматривает право его отозвать.",
            en: "Article 8 provides a right to withdraw it."),
        .. Links("correct-personal-data", PersonalDataLaw, CorrectionDemand, "ст. 8, ч. 2, п. 6",
            uk: "Стаття 8 дає право висунути вмотивовану вимогу змінити або знищити персональні дані, якщо вони недостовірні або обробляються незаконно.",
            ru: "Статья 8 позволяет предъявить мотивированное требование об изменении или уничтожении персональных данных, если они недостоверны или обрабатываются незаконно.",
            en: "Article 8 allows you to submit a reasoned request to change or destroy data that is inaccurate or unlawfully processed."),
        .. Links("correct-personal-data", PersonalDataLaw, CorrectionProcedure, "ст. 20, ч. 1",
            uk: "Стаття 20 визначає порядок внесення змін до даних.",
            ru: "Статья 20 регулирует внесение изменений.",
            en: "Article 20 governs changes to personal data."),
        .. Links("protect-personal-data", PersonalDataLaw, DataProtectionDuty, "ст. 24",
            uk: "Стаття 24 покладає обов’язок захищати дані від незаконної обробки, зокрема від незаконного доступу.",
            ru: "Статья 24 требует защищать сведения от незаконной обработки, в том числе доступа.",
            en: "Article 24 requires protection against unlawful processing, including unauthorised access."),
        .. Links("protect-personal-data", PersonalDataLaw, ComplaintRight, "ст. 8, ч. 2, п. 8",
            uk: "За статтею 8 ви можете заперечити проти обробки, звернутися до Уповноваженого Верховної Ради з прав людини або до суду.",
            ru: "По статье 8 можно возразить против обработки и обратиться к Уполномоченному Верховной Рады по правам человека или в суд.",
            en: "Under Article 8 you can object to processing or raise a complaint with the Ukrainian Parliament Commissioner for Human Rights or a court."),
        .. Links("access-own-data", PersonalDataLaw, AccessRights, "ст. 8, ч. 2, п. 2–3",
            uk: "Стаття 8 дає суб’єкту право на доступ до власних персональних даних і на інформацію про умови доступу до них.",
            ru: "Статья 8 закрепляет право доступа к своим персональным данным и к информации об условиях доступа.",
            en: "Article 8 provides access to your personal data and information on the terms of access."),
        .. Links("access-own-data", PersonalDataLaw, FreeAccess, "ст. 19, ч. 1",
            uk: "Стаття 16 регулює запит, а стаття 19 передбачає безоплатний доступ суб’єкта до даних про себе.",
            ru: "Статья 16 регулирует запрос, а статья 19 предусматривает, что доступ субъекта к данным о себе предоставляется бесплатно.",
            en: "Article 16 governs requests, while Article 19 provides that access to your own data is free.")
    ];

    private static ArticleEvidenceLink[] Links(
        string slug, Guid documentId, string excerpt, string sourceReference, string uk, string ru, string en) =>
    [
        new(slug, "uk", uk, documentId, excerpt, sourceReference),
        new(slug, "ru", ru, documentId, excerpt, sourceReference),
        new(slug, "en", en, documentId, excerpt, sourceReference)
    ];
}
