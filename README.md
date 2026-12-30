# Law Backend

ASP.NET Core API, EF Core и PostgreSQL. Библиотека юридических документов и
AI-сценарий с обязательными ссылками на документы.

[План MVP](PLAN.md) · [Работа с субагентами OpenCode](AGENTS.md)

## Запуск

Требуются .NET SDK 11 и Docker.

```bash
docker compose up --build
```

API: `http://localhost:8080`. Проверка запуска: `GET /health`.
Postgres хранит данные в томе `postgres_data`.
Для Vite-фронтенда настройте `VITE_API_URL=http://localhost:8080/api`.
По умолчанию CORS разрешён для `http://localhost:5173`; другие origin
задаются массивом `Cors:AllowedOrigins` (например, `Cors__AllowedOrigins__0`).

Для запуска API вне Docker:

```bash
docker compose up -d postgres
ASPNETCORE_ENVIRONMENT=Development dotnet run --project src/Law.Api --no-launch-profile --urls http://localhost:8080
```

Настройки:

| Ключ | Назначение |
| --- | --- |
| `ConnectionStrings:DefaultConnection` | Подключение к PostgreSQL |
| `Database:AutoMigrate` | Применять миграции перед запуском HTTP-сервера; по умолчанию `true` |
| `AI:AccessKey` | Ключ заголовка `X-API-Key` для AI; в production обязателен, не менее 32 символов |

В переменных окружения `:` заменяется на `__`.
CI запускает отдельный smoke-тест с `Database__AutoMigrate=false`:
`/health` проверяет запуск процесса, а доступность БД и запросы проверяются
интеграционными тестами с Postgres.

## Архитектура

Один сервис, четыре проекта с явными направлениями зависимостей:

```text
Api ──────────────► Application ──────► Domain
 │                      ▲                ▲
 └──► Infrastructure ───┴────────────────┘
```

| Проект | Ответственность |
| --- | --- |
| `Law.Domain` | Сущности, value objects, инварианты и лимиты данных |
| `Law.Application` | Сценарии `Library` и `AIGateway`, проверка запросов, порты внешних зависимостей |
| `Law.Infrastructure` | Реализация чтения через EF/Postgres, миграции, AI-провайдер |
| `Law.Api` | HTTP-контракты, контроллеры, ProblemDetails и сборка зависимостей |

`Program.cs` — composition root: связывает слои и запускает миграции.
Контроллеры вызывают прикладные сервисы; SQL находится в `DocumentReader`.
`Application` и `Domain` не зависят от ASP.NET Core или EF Core.

### Чтение документов

```text
DocumentsController → DocumentService → IDocumentReader → DocumentReader → Postgres
```

- `DocumentFilter` нормализует код страны; оба фильтра объединяются через AND.
- `Pagination` проверяет границы и вычисляет безопасный offset.
- `DocumentReader` применяет общие фильтры и устойчивую сортировку
  `CreatedAtUtc DESC, Id ASC`.
- Список проецируется в DTO прямо в запросе: `Content` не читается из БД.
  Полное содержимое и источники возвращаются отдельным запросом деталей.
- Чтение выполняется через `AsNoTracking`; `IQueryable` не выходит из Infrastructure.
- `total` и страница читаются двумя запросами: при конкурентной записи они могут
  отражать разные моменты времени.

### Ответ с источниками

```text
AiAskRequest → AIRequest.Create → AIService
                                  ├─ IDocumentReader: выбрать источники
                                  └─ IAIGateway: сформировать LegalAnswer
LegalAnswer → AiResponseMapper → HTTP
```

- `AIRequest` хранит проверенный неизменяемый снимок сообщений и фильтров.
- `AIService` ищет до пяти фрагментов по последнему вопросу пользователя.
  При отсутствии совпадений генератор не вызывается; API возвращает `404`.
- `IAIGateway` получает уже выбранные документы и не выбирает их самостоятельно.
  `StubAIGateway` не зависит от `DbContext`.
- Доменный `LegalAnswer` требует непустой ответ и хотя бы одну цитату.
- HTTP-формат, disclaimer и статистика токенов собраны в
  `AiResponseMapper`; время передаётся через `TimeProvider`.

По умолчанию используется заглушка. Можно выбрать NVIDIA NIM через `.env`
рядом с `docker-compose.yml` (файл игнорируется Git):

```dotenv
AI__Provider=nvidia
AI__DefaultModel=qwen/qwen4-35b-a3b
AI__Nvidia__ApiKey=ваш_ключ
```

Для запуска вне Compose экспортируйте эти переменные окружения; сам `dotnet run`
не загружает `.env`. Модель можно переопределить полем `model` запроса.
Backend передаёт NVIDIA вопрос, предыдущие сообщения пользователя/ассистента
и выдержки до 2048 символов из каждого выбранного документа. Это отправка
данных внешнему провайдеру; не используйте конфиденциальные документы без
соответствующего разрешения. Доступность моделей зависит от NVIDIA и аккаунта.

Документы фильтруются по стране и теме, а затем PostgreSQL ищет совпадения слов
в индексированных фрагментах их полного текста. Фрагменты пересобираются
автоматически при изменении `Content`; отсутствие совпадений не подменяется
новейшими документами. Поиск лексический, не семантический: словоформы,
переводы между языками и формулировки-синонимы могут не совпасть.
Для Украины используется приблизительный Snowball-стеммер PostgreSQL
`russian` (встроенного украинского стеммера нет); для остальных стран —
конфигурация `simple`. Украинская морфология покрыта не полностью.

NVIDIA возвращает структурированные утверждения и дословные цитаты. Сервер
проверяет, что каждый источник действительно был передан модели и каждая
цитата дословно присутствует в найденной выдержке. `claims[].citationIds`
ссылается на `sources[].citationId`. При отсутствии достаточных сведений
возвращается соответствующее сообщение и пустые списки claims/sources.
Проверка **не доказывает**, что цитата логически подтверждает утверждение или
что документ актуален. Обрывочный/неверный ответ модели отклоняется.

`usage.source` равен `provider` для полных данных NVIDIA, `unavailable` при
отсутствии этих данных, `estimated` для заглушки. Это статистика провайдера,
а не счёт за биллинг.

### Правила расширения

- Новый сценарий размещается рядом со своим модулем в `Application`.
- Интерфейсы нужны на границах внешних зависимостей: `IDocumentReader`,
  `IAIGateway`. Прикладные сервисы регистрируются как конкретные классы.
- Бизнес-инварианты остаются в `Domain`; ошибки входного запроса —
  `RequestValidationException` с именем поля.
- API переводит ошибки валидации и `ArgumentException` в `400` с телом
  `{ "message": "...", "statusCode": 400 }`. Успешные ответы не оборачиваются.
  Ошибка соединения или ответ с ошибкой от AI-провайдера возвращает `502`.
  Неожиданные исключения возвращают аналогичное тело с кодом `500` без деталей.
- Новые интеграции реализуются в `Infrastructure`; универсальные репозитории,
  отдельный mediator или новые проекты добавляются только при реальной потребности.

## API

- `GET /api/countries` → массив `{ id, code, name, nativeName, flag, officialLanguage }`
  по коду страны.
- `GET /api/topics?country=UA` → массив `{ id, name }` по названию и ID.
  Без `country` или с пустым значением возвращаются темы всех стран.
  Пробелы по краям и регистр игнорируются; код должен состоять из двух
  латинских букв, иначе `400`.

Оба справочника включают только записи с документами. Если совпадений нет,
ответ — `200` и `[]`. Для фильтров документов и AI передавайте `country`
из `code` страны и `topic` из `id` темы.

- `GET /api/documents?country=RU&topic=<guid>&page=1&pageSize=20`
  → `{ items, total, page, pageSize }`; размер страницы — от 1 до 100.
- `GET /api/documents/{id}` → документ с содержимым и `lawSources`, либо `404`.
- `POST /api/ai/ask`:

  ```json
  {
    "messages": [{ "role": "user", "content": "Какие документы доступны?" }],
    "country": "RU",
    "model": "stub"
  }
  ```

  Ответ содержит `choices`, `sources`, `claims`, `disclaimer`, `date`, `usage`.
  Контракт похож на Chat Completions, но не является полной реализацией OpenAI API:
  маршрут собственный, `finish_reason` — snake_case, поля `usage` —
  `promptTokens`, `completionTokens`, `totalTokens` и `source`.

## Проверка

```bash
dotnet test Law.slnx -c Release
dotnet ef migrations has-pending-model-changes \
  --project src/Law.Infrastructure --startup-project src/Law.Api
```

Для второй команды нужен установленный инструмент `dotnet-ef` версии 11.
Интеграционные тесты сами запускают временный Postgres через Testcontainers.
Проверки покрывают контракты API, реальные SQL-проекции, фильтры, пагинацию,
выбор источников, отмену запросов и направления зависимостей между слоями.
Тесты с реальными вызовами NVIDIA выполняются только при
`LAW_TEST_NVIDIA_LIVE=1`, `AI__Provider=nvidia` и настроенном ключе.

Инструкции для production, резервного копирования и GitHub Actions:
[`deploy/README.md`](deploy/README.md).
