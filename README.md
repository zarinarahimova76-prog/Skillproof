# SkillProof Backend

Backend платформы **SkillProof** — подтверждения профессиональных навыков и поиска работы.
Кандидат выполняет практические задания, оценщик (Evaluator) выставляет баллы по критериям, система
вычисляет и закрепляет за кандидатом **подтверждённые навыки**. Работодатели ищут кандидатов, публикуют
вакансии и обрабатывают отклики.

Backend (ASP.NET Core) + AI-помощники на Claude API + веб-интерфейс (`frontend/`, React).

## Стек

- .NET 10, C#, ASP.NET Core Web API, Clean Architecture
- EF Core 10 + PostgreSQL (Npgsql), миграции EF Core
- ASP.NET Core Identity, JWT access-токены + refresh-токены (ротация, отзыв)
- FluentValidation, Swagger/OpenAPI (Swashbuckle), версионирование API (`/api/v1`)
- Serilog, rate limiting, health checks
- xUnit (unit + integration, `WebApplicationFactory`)
- Docker / Docker Compose

## Структура

```
SkillProof-Backend/
├── SkillProof.slnx
├── Directory.Build.props
├── docker-compose.yml, .env.example, .dockerignore, .gitignore
├── db/schema.sql                 # идемпотентный SQL-скрипт схемы (из миграций)
├── src/
│   ├── Domain/                   # сущности, enum'ы, ScoringPolicy, ApplicationStatusRules
│   ├── Application/              # сервисы (use cases), DTO, валидаторы, абстракции (IAppDbContext и др.)
│   ├── Infrastructure/           # AppDbContext, конфигурации EF, миграции, Identity, JWT, файлы, e-mail
│   └── Api/                      # контроллеры, Program.cs, Swagger, обработка ошибок, Dockerfile
└── tests/
    ├── UnitTests/                # оценивание, правила статусов, валидаторы, хранилище файлов, токены
    └── IntegrationTests/         # сквозные сценарии через HTTP (SQLite in-memory или реальный PostgreSQL)
```

Зависимости слоёв: `Api → Infrastructure → Application → Domain`; `Api → Application`.
Application не знает о конкретной реализации БД, почты и файлов — только об интерфейсах.

## Модули

Auth, Users (админ-управление), профили кандидата и работодателя, компании (с участниками и верификацией),
навыки и категории, профессии, практические задания (с критериями оценки), назначения (Assignments),
решения (Submissions, файлы и ссылки), оценки (Assessments), подтверждённые навыки, поиск кандидатов,
вакансии, отклики, избранные кандидаты, уведомления, администрирование (пользователи, аудит, статистика).

## Роли

| Роль | Возможности |
|---|---|
| **Candidate** | свой профиль, опыт, образование, навыки; взять задание, сдать решение, смотреть свои оценки; откликаться на вакансии, отзывать отклик; уведомления |
| **Employer** | профиль работодателя, компании и участники, вакансии, отклики на свои вакансии, поиск кандидатов, избранное |
| **Evaluator** | создание и публикация заданий, очередь проверки, оценивание по критериям, запрос доработки |
| **Admin** | всё вышеперечисленное для управления + справочники (навыки, профессии), пользователи, аудит, статистика, верификация компаний |

Помимо ролей работает **ресурсная авторизация**: кандидат видит только свои назначения/решения/оценки,
работодатель — только свои вакансии и отклики на них, оценщик — только задания, к которым имеет доступ по правилам.
Все остальные эндпоинты по умолчанию требуют аутентификации (fallback-политика); анонимны только
регистрация/вход/refresh/сброс пароля и health checks.

## Бизнес-процессы

### Регистрация и вход
1. Регистрация кандидата/работодателя (`register/candidate`, `register/employer`). Роль через API задать нельзя
   (защита от mass assignment); Admin и Evaluator создаются администратором.
2. Подтверждение e-mail (по умолчанию обязательно, `Auth:RequireConfirmedEmail`), вход, JWT (по умолчанию 15 минут) + refresh-токен.
3. Refresh-токены хранятся как SHA-256-хэши, ротируются при каждом обновлении. Повторное использование
   уже отозванного токена отзывает всё «семейство» токенов (защита от кражи).
   Вход через Google (`google`): сервер проверяет ID-токен. При первом входе человек выбирает роль; к существующему аккаунту
   вход привязывается только для Gmail и Google Workspace. Если e-mail не был подтверждён, старый пароль сбрасывается.
4. Блокировка: 5 неудачных входов → 15 минут.

### Проверка навыков
1. Evaluator/Admin создаёт задание (черновик) с критериями (`maxScore`, связь критерия с навыками) и публикует его.
2. Кандидат берёт задание (`POST tasks/{id}/assignments`) — назначение со сроком. Не более 5 активных назначений одновременно.
   Просроченное назначение переходит в `Expired` и может быть перезапущено.
3. Кандидат создаёт решение (черновик), прикрепляет файлы/ссылки, отправляет (`submit`).
4. Evaluator берёт решение на проверку (`review`) — создаётся оценка, критерии копируются в оценку снимком.
5. Evaluator выставляет баллы (`PUT assessments/{id}/scores`) и либо завершает оценку (`complete`), либо
   запрашивает доработку (`request-revision`, кандидату добавляется 3 дня).
6. При завершении оценки рассчитываются проценты и подтверждаются навыки.
   **Подтверждённый навык не может появиться без завершённой оценки.** История оценок сохраняется:
   каждая попытка — отдельная оценка, баллы по навыкам — в `AssessmentSkillScore`.

### Алгоритм оценивания (прозрачный)
- `процент задания = сумма баллов / сумма максимумов × 100`.
- Процент по навыку считается только по критериям, связанным с этим навыком; если связанных критериев нет — используется процент задания.
- Агрегат по навыку — среднее по пройденным заданиям, взвешенное сложностью: Easy = 1, Medium = 2, Hard = 3, Expert = 4.
- Навык подтверждён, если есть хотя бы одно завершённое задание с результатом ≥ 50%.
- Уровень по агрегату: ≥50 Beginner, ≥70 Intermediate, ≥85 Advanced, ≥95 Expert; уровень ограничен сверху максимальной сложностью пройденных заданий.
- `VerifiedScore` профиля — среднее по подтверждённым навыкам.

Реализация — чистые функции в `src/Domain/Scoring/ScoringPolicy.cs`, покрыты юнит-тестами.

### Вакансии и отклики
- Вакансия: Draft → Published → Closed → Archived; публиковать и редактировать может только владелец (участник компании).
- Отклик кандидата на опубликованную вакансию. **Дубликаты запрещены** — уникальный индекс `(VacancyId, CandidateProfileId)` + проверка
  (гонки покрыты интеграционным тестом).
- Статусы: `Pending → Reviewing → Shortlisted → Interview → Accepted / Rejected`, кандидат может `Withdrawn`.
  Допустимые переходы — в `ApplicationStatusRules`; финальные статусы не меняются.
- Работодатель видит кандидатов только в рамках разрешённого: скрытые профили не находятся, контакты отдаются только
  при разрешении кандидата или после его отклика на вакансию работодателя.
- Уведомления создаются при ключевых событиях (оценка, отклик, смена статуса и т. д.).

## API

Базовый путь: `/api/v1`. Swagger UI: `/swagger` (включён в Development или при `Swagger__Enabled=true`).
Ошибки — RFC 7807 (`application/problem+json`) с полями `code` и `errors` (для валидации).

| Группа | Эндпоинты |
|---|---|
| `auth` | `POST register/candidate`, `register/employer`, `login`, `refresh`, `logout`, `logout-all`, `confirm-email`, `resend-confirmation`, `forgot-password`, `reset-password`, `change-password`; `GET me` |
| `admin` (Admin) | `GET users`, `users/{id}`; `POST users`; `PUT users/{id}/active`; `GET audit-logs`, `stats` |
| `skill-categories`, `skills`, `professions` | `GET` (все), `POST/PUT/DELETE` (Admin); `PUT professions/{id}/skills` |
| `companies` | `GET`, `GET mine`, `GET {id}`, `POST` (Employer), `PUT {id}`, `GET/POST members`, `DELETE members/{userId}`, `PUT {id}/verification` (Admin) |
| `candidates/me` (Candidate) | `GET`, `PUT`, `PUT visibility`, CRUD `experiences`, `educations`, `skills`; `GET verified-skills` |
| `employers/me` (Employer) | `GET`, `PUT` |
| `candidates` (Employer/Admin) | `GET` (поиск и фильтры, пагинация, сортировка), `GET {id}` |
| `favorites` (Employer) | `GET`, `POST/PUT/DELETE {candidateProfileId}` |
| `tasks` | `GET`, `GET {id}`; Admin/Evaluator: `POST`, `PUT`, `PATCH {id}/content`, `POST {id}/publish`, `{id}/archive`; Candidate: `POST {id}/assignments` |
| `assignments` | `GET mine`, `GET {id}`, `POST {id}/cancel`, `{id}/restart`, `GET/POST {id}/submissions` |
| `submissions` | `GET {id}`, `PUT {id}`, `POST {id}/links`, `{id}/files` (multipart), `{id}/submit`, `DELETE {id}/attachments/{aid}`, `GET {id}/attachments/{aid}/download`; Evaluator: `GET review-queue`, `POST {id}/review` |
| `assessments` | `GET mine`, `GET evaluated`, `GET {id}`, `PUT {id}/scores`, `POST {id}/complete`, `{id}/request-revision` |
| `vacancies` | `GET`, `GET mine`, `GET {id}`, `POST`, `PUT {id}`, `POST {id}/publish`, `close`, `archive`; `POST {id}/applications` (Candidate), `GET {id}/applications` (Employer) |
| `applications` | `GET mine`, `GET {id}`, `POST {id}/withdraw`, `PUT {id}/status` (Employer) |
| `notifications` | `GET`, `GET unread-count`, `POST {id}/read`, `POST read-all` |
| health | `GET /health/live`, `GET /health/ready` (проверяет БД) |

## AI-функции (Groq или Claude API)

Все обращения к модели идут только через backend (`IAiService` → `GroqAiService` или `AnthropicAiService`).
Ключ задаётся переменной `GROQ_API_KEY` (есть бесплатный тариф) или `ANTHROPIC_API_KEY` (платный) в `.env`, не в коде и не в git. Если заданы оба, работает Groq. **Без ключа AI-эндпоинты возвращают 503 `ai_unavailable`, остальное приложение работает**;
`GET /api/v1/ai/status` сообщает фронтенду, включены ли AI-функции.

| Функция | Эндпоинт | Роли |
|---|---|---|
| Черновик оценки решения | `POST ai/assessments/{id}/suggest` | Evaluator (автор оценки), Admin |
| Предварительная проверка своего решения | `POST ai/submissions/{id}/check` | Candidate (автор решения) |
| Подбор кандидатов для вакансии | `POST ai/vacancies/{id}/match-candidates` | Employer (участник компании), Admin |
| Генерация задания (создаётся **Draft**) | `POST ai/tasks/generate` | Evaluator, Admin |
| Советы по профилю | `POST ai/profile/tips` | Candidate |

Принципы:
- **Человек решает.** Черновик оценки нигде не сохраняется — Evaluator проверяет, правит и сам сохраняет/завершает оценку; задание создаётся только как Draft.
- **Ответ модели не доверяется:** баллы ограничиваются диапазоном критерия, неизвестные критерии/кандидаты отбрасываются, сгенерированное задание проходит те же валидаторы.
- **Что читает AI в решении:** текст и до 3 файлов txt/md/json/csv. Ссылки, PDF, архивы и изображения не читаются, об этом сказано модели.
- **Обезличивание:** в модель не отправляются имена, e-mail, телефоны, ссылки; кандидаты в подборе передаются под номерами, учитываются только видимые и активные профили.
- **Защита от prompt injection:** пользовательский текст передаётся блоком `<data>` с инструкцией игнорировать команды внутри него; результат всё равно валидируется.
- **Лимиты:** `RateLimiting:AiPerMinute` (по умолчанию 10 запросов/мин на пользователя) и `RateLimiting:AiPerDay` (15 в сутки) → 429. Таймаут и один повтор при 429/5xx (`Anthropic:*`).
- **Логи без персональных данных:** фиксируются функция, длительность, статус, расход токенов — но не содержимое запросов и ответов.
- Сбой провайдера → 502 `ai_failed`, неверный ключ → 503.

Groq: `Groq__ApiKey`, `Groq__Model` (по умолчанию `openai/gpt-oss-120b`), `Groq__Effort`, `Groq__MaxInputChars` (10 000: длиннее не помещается в бесплатный тариф, пользователь увидит подсказку сократить текст), `Groq__MaxOutputTokens`. Лимиты бесплатного тарифа общие на весь сайт: 100 запросов в сутки, 8000 токенов в минуту (декабрь 2026).

Claude: `Anthropic__ApiKey`, `Anthropic__Model` (по умолчанию `claude-sonnet-5-5`), `Anthropic__Effort` (глубина размышлений, `medium`; пустая строка для моделей без этой настройки), `Anthropic__TimeoutSeconds`, `Anthropic__MaxRetries`.

## Фронтенд (`frontend/`)

React 19 + TypeScript + Vite + Tailwind 4, интерфейс на русском. Типизированный клиент (`openapi-fetch`) генерируется из Swagger.

**Дизайн.** Направление «бумага и чернила»: тёплая светлая тема и тёмная тема, один акцент (цвет печати подтверждения), шрифты Source Serif 4 (заголовки и числа) и Onest (интерфейс), подключены локально. Токены цвета, радиусов и шрифтов лежат в одном месте: `src/index.css`. Базовые компоненты (Button, Field, Card, Badge, Tabs, Modal/Confirm, Toast, Skeleton, Empty, Seal, LevelMeter, Timeline): `src/components/ui.tsx`. Тема переключается в шапке и запоминается; уважается `prefers-color-scheme` и `prefers-reduced-motion`.

**Доказательства в интерфейсе.** Печать подтверждения, шкала уровня навыка, история подтверждений и профиль-доказательство (`src/components/ProofProfile.tsx`). Кандидат видит его глазами работодателя на странице `/profile/preview`, работодатель на `/candidates/:id`. Публичной ссылки без входа нет: для неё нужен отдельный открытый эндпоинт API.

- Страницы: лендинг, вход/регистрация, подтверждение e-mail, профиль (вкладки и индикатор готовности), каталог заданий, решение, навыки, вакансии и отклики, избранное, уведомления, поиск кандидатов, панели оценщика и администратора.
- JWT с автоматическим обновлением по refresh-токену, защита маршрутов по ролям, состояния загрузки (скелетоны), пустые состояния, ошибки, тосты и подтверждение опасных действий.
- AI-кнопки (черновик оценки, подбор кандидатов, генерация задания, советы по профилю) неактивны, пока на сервере не задан `GROQ_API_KEY` или `ANTHROPIC_API_KEY`.
- В production nginx отдаёт SPA и проксирует `/api/` на API (один origin, CORS не нужен). В dev Vite проксирует `/api` на `http://localhost:8081`.

```bash
cd frontend
npm ci
npm run dev        # http://localhost:3000
npm run lint       # ESLint
npm run typecheck  # tsc
npm run build
npm run gen:api    # перегенерировать src/api/schema.d.ts из запущенного API (нужен TypeScript 5.9)
```

Адреса в Docker: интерфейс `http://localhost:3000` (`FRONTEND_PORT`), API и Swagger `http://localhost:8081` (`API_PORT`). Всё поднимается командой `docker compose up -d --build`. Если почта не настроена, ссылка подтверждения e-mail пишется в лог: `docker compose logs api`.

## Безопасность

- JWT с проверкой issuer/audience/lifetime, ключ ≥ 32 символа; секреты **не хранятся в коде** — только переменные окружения / user-secrets.
- Роли + ресурсные проверки владельца; DTO без служебных полей (mass assignment исключён).
- Rate limiting: глобальный (по пользователю/IP), строгий для auth-эндпоинтов, отдельный для загрузки файлов (`RateLimiting:*`).
- Файлы: белый список расширений, проверка сигнатур (magic bytes), лимит 10 МБ, серверное имя (GUID), защита от path traversal,
  тип содержимого определяется по расширению, скачивание только владельцем/оценщиком.
- Централизованная обработка ошибок (без утечки stack trace), security-заголовки, CORS по настройкам (`Cors:AllowedOrigins`), структурные логи (Serilog).
- Многошаговые операции выполняются в транзакциях (`ITransactionRunner`); оптимистичные конфликты → 409.

## Конфигурация

Конфигурация — `appsettings.json` (без секретов) + переменные окружения (`Раздел__Ключ`) + user-secrets.

| Параметр | Описание |
|---|---|
| `ConnectionStrings__Postgres` | строка подключения PostgreSQL (**обязательно**) |
| `Jwt__SigningKey` | ключ подписи JWT, ≥ 32 символа (**обязательно**) |
| `Database__Initialization` | `Migrate` (по умолчанию в Docker) / `EnsureCreated` / `None` |
| `Bootstrap__AdminEmail`, `Bootstrap__AdminPassword` | первый администратор, создаётся при старте, если заданы оба |
| `Auth__RequireConfirmedEmail` | требовать подтверждение e-mail (по умолчанию `true`) |
| `Auth__GoogleClientId` | Client ID веб-приложения Google; включает кнопку «Продолжить с Google». Адрес сайта должен быть в Authorized JavaScript origins |
| `Brevo__ApiKey`, `Brevo__FromEmail` | отправка писем через Brevo по HTTPS (нужны оба; главнее SMTP) |
| `Smtp__Host` (+ порт, логин, пароль) | отправка писем через SMTP |
| `Email__LogBodies` | без почты писать письма в лог. По умолчанию `false`; включено в Development и `docker-compose.yml`. На публичном сервере не включать: в письмах есть ссылки для смены пароля |
| `FileStorage__RootPath` | каталог загрузок |
| `Swagger__Enabled` | включить Swagger вне Development |
| `Cors__AllowedOrigins` | разрешённые источники |
| `RateLimiting__AuthPerMinute`, `GlobalPerMinute`, `UploadPerMinute`, `AiPerMinute` | лимиты |
| `Groq__ApiKey` | бесплатный AI (Groq); главнее ключа Claude |
| `Anthropic__ApiKey`, `Anthropic__Model` | Claude API для AI-функций (без обоих ключей AI выключен) |
| `Bootstrap__StarterTasks` | один раз добавить стартовый каталог из 39 заданий: лёгкое, среднее и сложное для каждого навыка (по умолчанию `true`) |

Роли (Admin, Candidate, Employer, Evaluator) создаются инициализатором автоматически. При первом запуске один раз добавляется стартовый каталог заданий (`StarterCatalog.cs`) от имени «Команда SkillProof»: у этой записи нет пароля, войти под ней нельзя. Других сид-данных нет.

## Запуск локально (без Docker)

Нужны .NET SDK 10 и PostgreSQL.

```bash
cd src/Api
dotnet user-secrets init
dotnet user-secrets set "ConnectionStrings:Postgres" "Host=localhost;Port=5432;Database=skillproof;Username=postgres;Password=<пароль>"
dotnet user-secrets set "Jwt:SigningKey" "<случайная строка не короче 32 символов>"
dotnet user-secrets set "Bootstrap:AdminEmail" "admin@example.com"
dotnet user-secrets set "Bootstrap:AdminPassword" "<надёжный пароль>"
dotnet run
```

В режиме Development приложение слушает `http://localhost:5080`, Swagger — `http://localhost:5080/swagger`.
Миграции применяются при старте (`Database:Initialization=Migrate`); задать режим можно в user-secrets.

## Запуск в Docker

```bash
cp .env.example .env      # задайте POSTGRES_PASSWORD, JWT_SIGNING_KEY, данные администратора
docker compose up -d --build
docker compose ps         # postgres и api должны быть healthy
curl http://localhost:${API_PORT:-8080}/health/ready   # порт задаётся API_PORT в .env (в .env.example — 8081)
```

- `postgres` — данные в именованном томе `pgdata`, healthcheck `pg_isready`.
- `api` стартует только после `service_healthy` у postgres, применяет миграции, имеет healthcheck `/health/ready`; загрузки — том `uploads`.
- Секреты берутся из `.env` (он в `.gitignore`). Swagger в контейнере включён (`Swagger__Enabled: "true"` в compose); для продакшена уберите эту строку.
- Остановка: `docker compose down` (данные сохраняются); с удалением данных: `docker compose down -v`.

## Миграции

```bash
dotnet tool install --global dotnet-ef            # один раз
# добавить миграцию
dotnet ef migrations add <Name> -p src/Infrastructure -s src/Api -o Persistence/Migrations
# применить к БД
dotnet ef database update -p src/Infrastructure -s src/Api
# проверить, что модель и миграции согласованы
dotnet ef migrations has-pending-model-changes -p src/Infrastructure -s src/Api
# сгенерировать идемпотентный SQL
dotnet ef migrations script --idempotent -p src/Infrastructure -s src/Api -o db/schema.sql
```

Для design-time нужна строка подключения (`ConnectionStrings__Postgres` в окружении) — в репозитории её нет.

## Тесты

```bash
dotnet test                       # все тесты
dotnet test tests/UnitTests
dotnet test tests/IntegrationTests
```

- **Unit** — алгоритм оценивания, уровни, правила статусов откликов и назначений, валидаторы, безопасность файлового хранилища, токены.
- **Integration** — реальное приложение через `WebApplicationFactory`: регистрация/вход/ротация и reuse-detection refresh-токенов, блокировка,
  rate limiting, роли и чужие ресурсы (403/404), mass assignment, профили, справочники, задания, загрузка файлов, дедлайны (управляемые часы),
  полный цикл оценки и подтверждения навыка, запрос доработки, поиск и видимость кандидатов, избранное, вакансии, отклики (в т. ч. конкурентные дубликаты), уведомления, health, Swagger.
- По умолчанию интеграционные тесты идут на SQLite in-memory (быстро, без инфраструктуры). Для проверки на **реальном PostgreSQL с миграциями**
  задайте переменную — каждый тестовый класс получит свою временную БД, которая удаляется после прогона:

```bash
TEST_POSTGRES_CONNECTION="Host=localhost;Port=5432;Database=postgres;Username=postgres;Password=<пароль>" dotnet test tests/IntegrationTests
```

Учётная запись должна иметь право `CREATE DATABASE`.

## Известные ограничения

- Access-токен остаётся действительным до истечения срока (15 минут) даже после смены пароля или logout; refresh-токены при этом отзываются.
- Без настроенной почты (`Brevo__*` или `Smtp__*`) письма не уходят, а сброс пароля отвечает 503.
- Файлы хранятся на локальном диске (том Docker); для нескольких инстансов нужно общее хранилище.

## Хостинг на Railway

Корневой `Dockerfile` собирает API и фронтенд в один контейнер. Сервисы одного проекта:

1. **Postgres** — база из каталога Railway.
2. **SkillProof** — этот репозиторий, корень. Переменные:

   ```
   ConnectionStrings__Postgres=Host=${{Postgres.PGHOST}};Port=${{Postgres.PGPORT}};Database=${{Postgres.PGDATABASE}};Username=${{Postgres.PGUSER}};Password=${{Postgres.PGPASSWORD}}
   Auth__RequireConfirmedEmail=false
   Brevo__ApiKey=<ключ API из Brevo>
   Brevo__FromEmail=<адрес отправителя, подтверждённый в Brevo>
   Bootstrap__AdminEmail=<почта администратора>
   Bootstrap__AdminPassword=<пароль администратора>
   ```

   `Jwt__SigningKey` можно не задавать: контейнер создаст случайный ключ при запуске. Для нескольких реплик задайте общий
   (`openssl rand -base64 48`). `Auth__RequireConfirmedEmail=false` нужен, пока не настроена почта. SMTP на бесплатном тарифе
   Railway закрыт, поэтому письма идут через API Brevo. Чтобы загруженные файлы переживали перезапуск,
   подключите volume на `/app/uploads` и добавьте `RAILWAY_RUN_UID=0`.
3. **Планировщик дома** — этот же репозиторий, Root Directory `sites/domplanner`.
