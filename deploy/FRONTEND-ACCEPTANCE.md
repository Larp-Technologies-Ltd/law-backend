# Частичная приёмка Law · 31.12.2026

В [публичном списке организации](https://github.com/orgs/Larp-Technologies-Ltd/repositories)
есть `law-backend` и `law-frontend`. В [LawLibrary.tsx на ae68bc9](https://github.com/Larp-Technologies-Ltd/law-frontend/blob/ae68bc9b5f8694e5c3e80107e4227160c2caf7a7/src/features/library/components/LawLibrary.tsx)
каталог фильтрует `mockDocuments`. URL стенда в документации и профиле
репозитория не найден, GitHub Pages выключен, список GitHub Deployments пуст.
На `https://samedy.xyz` открывается портфолио Yuriy Tsapiy.

## Публичный API

База: `https://law-api.samedy.xyz/api`. Для `/countries` передать `Origin`
в GET и OPTIONS, для OPTIONS добавить `Access-Control-Request-Method: GET`.
Оба origin получили `200` и `204` соответственно. В обоих ответах для
`https://samedy.xyz` заголовок `Access-Control-Allow-Origin` совпал с origin,
для `https://example.org` отсутствовал.

В Chromium 159 с `https://samedy.xyz` через `fetch` без учётных данных
(`Accept-Language: en`) прошла цепочка GET:

1. `/countries` → `UA` → `/topics?country=UA` → `Information law`.
2. `/documents?country=UA&topic=1b0f6dd8-10bb-4ca6-8ddf-dd863eb05b54`
   → закон №2939-VI, ID `030f85ac-f276-5b25-a5e9-0cc752af093c`.
3. `/articles/access-restrictions/evidence?language=en` → первая привязка
   указывает на тот же ID. Открыли `/documents/{documentId}`:
   `content.slice(4765, 4765 + 745) === excerpt` вернуло `true` (UTF-16).
   Отдельно проверили `body.includes(claim)` для
   `/articles/access-restrictions?language=en` → `true`.

[Приёмка на staging](README.md#frontend-acceptance-on-staging) остаётся открытой:
нужен URL клиента Law с подключённым каталогом. Выбор через интерфейс,
вопрос через сервер клиента и подсветку ответа не проверяли. AI не вызывали.
