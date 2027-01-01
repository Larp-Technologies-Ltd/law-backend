# Meridian и Law API

## Назначение

Meridian объединяет три сайта через общий вход и оркестратор. Репозиторий оркестратора:
[Larp-Technologies-Ltd/meridian-orchestrator](https://github.com/Larp-Technologies-Ltd/meridian-orchestrator).

Production-адреса:

- Law API: <https://law-api.samedy.xyz>
- Orchestrator: <https://orchestrator.samedy.xyz>
- OIDC issuer: <https://auth.samedy.xyz/realms/meridian>
- Audience для Law API: `law-api`
- OIDC client: `meridian-law`

Frontend к этой интеграции пока не подключён.

## Подключение чатов

Маршруты чатов в Law API включаются настройкой `Chats:Enabled`. Для
аутентификации API проверяет Bearer JWT по authority (issuer) и audience,
а также требует ровно по одному непустому claim `iss` и `sub`. Владелец чата
определяется парой issuer и subject; токен должен иметь допустимую подпись,
срок действия и точное значение audience.

Настройки для указанного окружения:

```text
Chats__Enabled=true
Chats__Authority=https://auth.samedy.xyz/realms/meridian
Chats__Audience=law-api
Chats__RetentionDays=30
```

`meridian-law` — имя OIDC-клиента в системе Meridian, а не значение
`Chats__Audience`: API ожидает audience `law-api`. Секреты и клиентские
учётные данные должны храниться только в защищённой конфигурации соответствующих
систем; не добавляйте их в репозиторий или frontend bundle.

Основные маршруты и поведение описаны в разделе
[«Чаты и веб-поиск»](../README.md#чаты-и-веб-поиск). Все операции чатов требуют
`Authorization: Bearer <access_token>`. Чаты принадлежат аутентифицированному
пользователю; чужой или истёкший чат возвращает `404`. Срок хранения задаётся
на сервере.

## Мост агентов — отдельный механизм

Bridge API не использует OIDC JWT как ключ агента. Он включается независимо
через `Bridge:Enabled` и аутентифицирует агентов отдельными серверными
`X-Agent-Key`. Не используйте `meridian-law`, токен пользователя или ключ
AI вместо ключа агента. Подробности — в разделе
[«Мост между сайтами и оркестратором»](../README.md#мост-между-сайтами-и-оркестратором)
и [«Настройка моста»](../README.md#настройка-моста).

## Проверка связи

Откройте [статус Law](https://law-api.samedy.xyz/api/agents/status) и
[статус оркестратора](https://orchestrator.samedy.xyz/api/agents/status).
В текущей конфигурации оба сервиса возвращают `name: "Meridian"`,
`status: "ready"` и `agentCount: 1`. Оркестратор проверяет готовность Law
и отправляет сигнал каждые 30 секунд. В Law агент `law` подтверждает
доступность PostgreSQL. Статус не проверяет квоту NVIDIA.

Для проверки входа откройте [конфигурацию OIDC](https://auth.samedy.xyz/realms/meridian/.well-known/openid-configuration)
и сверьте `issuer`. Для браузера нужен Authorization Code с PKCE S256
и точным адресом возврата. Запросы к `/api/chats` без JWT должны получать 401.
Для создания согласия сервер сайта передаёт одновременно ключ моста и JWT
пользователя. Пример и обработка отказа — в разделе
[«Статус и согласия агентов»](../README.md#статус-и-согласия-агентов).

## Согласия между сайтами

Клиенты `meridian-tech` и `meridian-hygiene` сохраняют свои аудитории
`tech-api` и `hygiene-api`. Для доступа к согласиям добавьте им mapper
`consent audience` с аудиторией `meridian-consents` только в access token.
Новый realm содержит эти mapper; существующий Keycloak не обновляет realm
повторным импортом при старте. В Law задайте в `bridge.env`
`Bridge__ConsentAudience=meridian-consents`. Получите новые токены после
изменения. Для токена без `law-api` проверьте `200` на
`GET /api/agents/consents` и `401` на `GET /api/chats`.
При одинаковых `iss` и `sub` пользователь видит общую очередь на трёх сайтах.
Идентификатор агента при создании и получении решения задаётся `X-Agent-Key`.
При смене версии на PostgreSQL не смешивайте новые и старые экземпляры;
см. [правила перехода и восстановления](../README.md#статус-и-согласия-агентов).

## Границы текущей интеграции

- Наличие production URL и параметров Meridian само по себе не включает чаты
  или Bridge: серверные флаги и значения конфигурации должны быть заданы
  оператором.
- Frontend ещё не подключён; эту страницу нельзя считать инструкцией по
  настройке браузерного клиента или CORS для Meridian.
- Настройка, публикация и эксплуатация окружений выполняются отдельно от
  репозитория Law Backend.
