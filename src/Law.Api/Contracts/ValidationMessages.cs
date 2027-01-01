using Law.Application.Validation;

namespace Law.Api.Contracts;

internal static class ValidationMessages
{
    public static ApiError ToApiError(this ValidationFailure failure, string language)
    {
        var message = failure.Error switch
        {
            ValidationError.CountryCode => language.Pick(
                "Country code must contain two Latin letters.",
                "Код країни має містити дві латинські літери.",
                "Код страны должен содержать две латинские буквы."),
            ValidationError.LanguageCode => language.Pick(
                "Language code is invalid.",
                "Код мови некоректний.",
                "Код языка некорректен."),
            ValidationError.SupportedLanguage => language.Pick(
                "Supported languages: en, uk, ru.",
                "Підтримувані мови: en, uk, ru.",
                "Поддерживаемые языки: en, uk, ru."),
            ValidationError.ArticleSlug => language.Pick(
                "Article slug is invalid.",
                "Ідентифікатор статті некоректний.",
                "Идентификатор статьи некорректен."),
            ValidationError.QueryLength => language.Pick(
                $"Search query must be at most {failure.Limit} characters.",
                $"Пошуковий запит має містити не більше {failure.Limit} символів.",
                $"Поисковый запрос должен содержать не более {failure.Limit} символов."),
            ValidationError.QueryNullCharacter => language.Pick(
                "Search query must not contain null characters.",
                "Пошуковий запит не має містити нульових символів.",
                "Поисковый запрос не должен содержать нулевых символов."),
            ValidationError.PageMinimum => language.Pick(
                "Page must be at least 1.",
                "Номер сторінки має бути не менше 1.",
                "Номер страницы должен быть не меньше 1."),
            ValidationError.PageMaximum => language.Pick(
                "Page value is too large.",
                "Значення сторінки завелике.",
                "Значение страницы слишком велико."),
            ValidationError.PageSize => language.Pick(
                $"Page size must be between 1 and {failure.Limit}.",
                $"Розмір сторінки має бути від 1 до {failure.Limit}.",
                $"Размер страницы должен быть от 1 до {failure.Limit}."),
            ValidationError.MessagesRequired => language.Pick(
                "The messages list must contain at least one message.",
                "Додайте хоча б одне повідомлення.",
                "Добавьте хотя бы одно сообщение."),
            ValidationError.MessageCount => language.Pick(
                $"Too many messages; the limit is {failure.Limit}.",
                $"Забагато повідомлень; обмеження — {failure.Limit}.",
                $"Слишком много сообщений; ограничение — {failure.Limit}."),
            ValidationError.NullMessage => language.Pick(
                "Messages must not contain null entries.",
                "Список повідомлень не має містити порожніх елементів.",
                "Список сообщений не должен содержать пустых элементов."),
            ValidationError.Role => language.Pick(
                "Each entry in messages must have a valid role: system, user, assistant, tool or developer.",
                "Роль повідомлення некоректна.",
                "Роль сообщения некорректна."),
            ValidationError.ContentRequired => language.Pick(
                "Message content is required.",
                "Потрібно вказати текст повідомлення.",
                "Необходимо указать текст сообщения."),
            ValidationError.ContentLength => language.Pick(
                $"Message content must be at most {failure.Limit} characters.",
                $"Текст повідомлення має містити не більше {failure.Limit} символів.",
                $"Текст сообщения должен содержать не более {failure.Limit} символов."),
            ValidationError.TotalLength => language.Pick(
                $"Combined message content must be at most {failure.Limit} characters.",
                $"Загальний текст повідомлень має містити не більше {failure.Limit} символів.",
                $"Общий текст сообщений должен содержать не более {failure.Limit} символов."),
            ValidationError.UserRequired => language.Pick(
                "At least one user message is required.",
                "Потрібне хоча б одне повідомлення користувача.",
                "Требуется хотя бы одно сообщение пользователя."),
            ValidationError.ModelLength => language.Pick(
                $"Model name must be at most {failure.Limit} characters.",
                $"Назва моделі має містити не більше {failure.Limit} символів.",
                $"Название модели должно содержать не более {failure.Limit} символов."),
            ValidationError.ModelFormat => language.Pick(
                "Model name may contain only letters, digits and the characters . _ / - : and must start with a letter or digit.",
                "Назва моделі може містити лише літери, цифри та символи . _ / - : і має починатися з літери або цифри.",
                "Название модели может содержать только буквы, цифры и символы . _ / - : и должно начинаться с буквы или цифры."),
            _ => language.Pick(
                "Invalid request.",
                "Некоректний запит.",
                "Некорректный запрос.")
        };

        return new ApiError(message, 400);
    }
}
