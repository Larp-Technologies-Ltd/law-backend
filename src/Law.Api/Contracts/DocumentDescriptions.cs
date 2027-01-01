namespace Law.Api.Contracts;

internal static class DocumentDescriptions
{
    public static string DisplayTitle(string title, string language) => title switch
    {
        "Конституція України" => language.Pick("Constitution of Ukraine", title, "Конституция Украины"),
        "№2939-VI Про доступ до публічної інформації" => language.Pick(
            "No. 2939-VI On Access to Public Information", title, "№ 2939-VI О доступе к публичной информации"),
        "The Constitution of the United States (1787, Articles I–VII)" => language.Pick(
            title, "Конституція США (1787, статті I–VII)", "Конституция США (1787, статьи I–VII)"),
        "The Constitution of the Kingdom of Norway (English, May 2018)" => language.Pick(
            title, "Конституція Королівства Норвегія (англійською, травень 2018)",
            "Конституция Королевства Норвегия (на английском, май 2018)"),
        "Konstytucja Rzeczypospolitej Polskiej z dnia 2 kwietnia 1997 r." => language.Pick(
            "Constitution of the Republic of Poland of 2 April 1997",
            "Конституція Республіки Польща від 2 квітня 1997 року",
            "Конституция Республики Польша от 2 апреля 1997 года"),
        "Gesetz über das Bundesamt für Sicherheit in der Informationstechnik und über die Sicherheit in der Informationstechnik von Einrichtungen (BSI-Gesetz – BSIG)" => language.Pick(
            "Act on the Federal Office for Information Security and on the Information Security of Entities (BSI Act – BSIG)",
            "Закон про Федеральне відомство з інформаційної безпеки та про інформаційну безпеку установ (Закон BSI — BSIG)",
            "Закон о Федеральном ведомстве по информационной безопасности и об информационной безопасности организаций (Закон BSI — BSIG)"),
        "Bundesdatenschutzgesetz (BDSG)" => language.Pick(
            "Federal Data Protection Act (BDSG)",
            "Федеральний закон про захист даних (BDSG)",
            "Федеральный закон о защите данных (BDSG)"),
        _ => title
    };

    private const string Suffix = " Актуальность и юридическая сила не проверены. Автоматическое извлечение; сверяйте с первоисточником. SHA-256 текста: ";
    private const string Law2939 = "Ukrainian-language text supplied by the Ministry of Justice of Ukraine; includes amendments through 4321-IX of 2025-03-25. This extracted snapshot does not establish the law's currentness, legal force, or applicability; verify the current official text before relying on it.";

    public static string? Localize(string? description, string language)
    {
        if (description is null)
            return description;
        if (description.StartsWith("de: Deutsch.", StringComparison.Ordinal))
            return TranslateStatus(description, language) ?? description;
        if (language == "ru" && description != Law2939)
            return description;

        if (description == Law2939)
            return language.Pick(Law2939,
                "Текст українською мовою надано Міністерством юстиції України; містить зміни до № 4321-IX від 2025-03-25 включно. Цей вилучений знімок не встановлює актуальності, юридичної сили чи застосовності закону; перед використанням перевірте чинний офіційний текст.",
                "Текст на украинском языке предоставлен Министерством юстиции Украины; содержит изменения по № 4321-IX от 2025-03-25 включительно. Этот извлечённый снимок не устанавливает актуальность, юридическую силу или применимость закона; перед использованием проверьте действующий официальный текст.");

        var separator = description.LastIndexOf(Suffix, StringComparison.Ordinal);
        if (separator < 0)
            return description;
        var hash = description[(separator + Suffix.Length)..];
        if (hash.Length != 64 || hash.Any(c => !(c is >= '0' and <= '9' or >= 'a' and <= 'f')))
            return description;
        var status = TranslateStatus(description[..separator], language);
        return AppendWarning(description, status, language, hash);
    }

    private static string? TranslateStatus(string text, string language) =>
        text switch
        {
            "uk: украинский. PDF КСУ перечисляет изменения по 3 сентября 2019 года." =>
                language.Pick("uk: Ukrainian. The CCU PDF lists amendments through 3 September 2019.",
                    "uk: українська. PDF КСУ перелічує зміни до 3 вересня 2019 року включно.", ""),
            "en: английский. Историческая транскрипция 1787 года: преамбула и статьи I–VII. Без подписей и последующих поправок; отдельные положения изменены или отменены." =>
                language.Pick("en: English. Historical 1787 transcript: preamble and Articles I–VII. Without signatures or subsequent amendments; some provisions have been changed or repealed.",
                    "en: англійська. Історична транскрипція 1787 року: преамбула та статті I–VII. Без підписів і подальших поправок; окремі положення змінено або скасовано.", ""),
            "pl: польский. Сводный текст Сейма (U), Dz.U. 1997 nr 78 poz. 483, отметка PDF 2015-01-07. Справочная редакция." =>
                language.Pick("pl: Polish. Consolidated Sejm text (U), Dz.U. 1997 nr 78 poz. 483, PDF dated 2015-01-07. Reference edition.",
                    "pl: польська. Зведений текст Сейму (U), Dz.U. 1997 nr 78 poz. 483, позначка PDF 2015-01-07. Довідкова редакція.", ""),
            "en: английский перевод парламента с поправками по май 2018 года. Для правового применения необходима сверка с норвежским оригиналом." =>
                language.Pick("en: Parliament's English translation with amendments through May 2018. Legal use requires comparison with the Norwegian original.",
                    "en: англійський переклад парламенту зі змінами до травня 2018 року включно. Для правового застосування необхідно звірити з норвезьким оригіналом.", ""),
            "de: Deutsch. Originalfassung: BGBl. 2025 I Nr. 301 vom 05.12.2025, ausgefertigt am 02.12.2025; in Kraft seit 06.12.2025. Extrahiert aus Artikel 1 der amtlichen Verkündung. Nicht mit späteren Änderungen konsolidiert. Automatische Textextraktion; Zitate mit der amtlichen Quelle abgleichen." =>
                language.Pick(
                    "de: German. Original version: Federal Law Gazette 2025 I No. 301 of 5 December 2025, enacted on 2 December 2025; in force since 6 December 2025. Extracted from Article 1 of the official promulgation. Not consolidated with later amendments. Automatic text extraction; verify quotations against the official source.",
                    "de: німецька. Первісна редакція: Федеральний вісник законів 2025 I № 301 від 05.12.2025, ухвалений 02.12.2025; чинний з 06.12.2025. Вилучено зі статті 1 офіційного оприлюднення. Не зведено з пізнішими змінами. Автоматичне вилучення тексту; звіряйте цитати з офіційним джерелом.",
                    "de: немецкий. Первоначальная редакция: Федеральный вестник законов 2025 I № 301 от 05.12.2025, принят 02.12.2025; действует с 06.12.2025. Извлечено из статьи 1 официального опубликования. Не сведено с последующими изменениями. Автоматическое извлечение текста; сверяйте цитаты с официальным источником."),
            "de: Deutsch. Amtliche konsolidierte Fassung aus Gesetze-im-Internet. Stand laut PDF-Kopf: zuletzt geändert durch Art. 3 G v. 3.7.2026 I Nr. 199. Automatische Textextraktion; Geltung am Stichtag gesondert prüfen. Automatische Textextraktion; Zitate mit der amtlichen Quelle abgleichen." =>
                language.Pick(
                    "de: German. Official consolidated version from Gesetze-im-Internet. According to the PDF heading, last amended by Article 3 of the Act of 3 July 2026, Federal Law Gazette I No. 199. Automatic text extraction; verify separately whether it is in force on the relevant date. Automatic text extraction; verify quotations against the official source.",
                    "de: німецька. Офіційна зведена редакція з Gesetze-im-Internet. За заголовком PDF, востаннє змінена статтею 3 Закону від 03.07.2026, Федеральний вісник законів I № 199. Автоматичне вилучення тексту; окремо перевірте чинність на відповідну дату. Автоматичне вилучення тексту; звіряйте цитати з офіційним джерелом.",
                    "de: немецкий. Официальная консолидированная редакция с Gesetze-im-Internet. Согласно заголовку PDF, в последний раз изменена статьёй 3 Закона от 03.07.2026, Федеральный вестник законов I № 199. Автоматическое извлечение текста; отдельно проверьте действие на соответствующую дату. Автоматическое извлечение текста; сверяйте цитаты с официальным источником."),
            _ => null
        };

    private static string AppendWarning(string description, string? status, string language, string hash)
    {
        if (status is null)
            return description;
        return status + language.Pick(
            " Currentness and legal force have not been verified. Automatically extracted; check against the original source. SHA-256 of text: ",
            " Актуальність і юридичну силу не перевірено. Автоматичне вилучення; звіряйте з першоджерелом. SHA-256 тексту: ",
            Suffix) + hash;
    }
}
