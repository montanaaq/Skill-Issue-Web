# Skill Issue

Skill Issue — учебное веб-приложение для поиска команды в IT-проекты

## Требования

- .NET 10 SDK.
- Docker с Docker Compose.
- Bash и клиент PostgreSQL `psql` для `sql/update.sh`.
- Современный браузер с включённым JavaScript.
- Ключ API Groq для функций ИИ. Остальные функции работают без ключа.

## Настройка

Скопируйте пример конфигурации:

```bash
cp .env.example .env
```

Укажите непустой пароль локальной базы данных в `.env`. Например:

```dotenv
POSTGRES_HOST=127.0.0.1
POSTGRES_PORT=15432
POSTGRES_DB=skill_issue
POSTGRES_USER=skill_issue
POSTGRES_PASSWORD='change-this-local-password'
LLM_API_KEY=''
LLM_ENDPOINT=https://api.groq.com/openai/v1/chat/completions
LLM_MODEL=openai/gpt-oss-20b
```

## Подготовка базы данных

Запустите PostgreSQL:

```bash
docker compose up -d --wait
```

Основной Compose-файл запускает только PostgreSQL. Схема базы данных и само
приложение автоматически не запускаются. Для новой пустой базы один раз создайте
схему:

```bash
docker compose exec -T postgres sh -c 'psql --set=ON_ERROR_STOP=1 --username="$POSTGRES_USER" --dbname="$POSTGRES_DB"' < sql/schema.sql
```

Примените миграции, функции и процедуры:

```bash
bash sql/update.sh
```

Сначала загрузите справочник навыков, затем демонстрационные проекты и кандидатов:

```bash
docker compose exec -T postgres sh -c 'psql --set=ON_ERROR_STOP=1 --username="$POSTGRES_USER" --dbname="$POSTGRES_DB"' < sql/seeder/seed-skills.sql
docker compose exec -T postgres sh -c 'psql --set=ON_ERROR_STOP=1 --username="$POSTGRES_USER" --dbname="$POSTGRES_DB"' < sql/seeder/seed-teams.sql
docker compose exec -T postgres sh -c 'psql --set=ON_ERROR_STOP=1 --username="$POSTGRES_USER" --dbname="$POSTGRES_DB"' < sql/seeder/seed-candidates.sql
```

`seed-teams.sql` создаёт проекты для просмотра и фильтрации.
`seed-candidates.sql` добавляет проект **Campus Planner — Candidate Demo**,
две позиции и восемь кандидатов с разными наборами навыков.
Пароли существующих демоаккаунтов
осле получения изменений SQL запускайте
`bash sql/update.sh`. Не запускайте `schema.sql` повторно: он создаёт типы и таблицы,
не заменяя существующие. Данные PostgreSQL хранятся в томе Compose `postgres_data`.

## Запуск сервера

```bash
dotnet build SkillIssue.slnx
dotnet run --project SkillIssue.csproj
```

Откройте [http://localhost:5173/](http://localhost:5173/).
Адрес сервера сейчас задан в `Configuration/AppSettings.cs`.
Для остановки сервера нажмите `Ctrl+C` в его терминале.
Чтобы остановить PostgreSQL с сохранением тома данных:

```bash
docker compose stop
```

## Работа с приложением

| Страница | Назначение | Доступ |
| --- | --- | --- |
| `/` | Выбор навыков для поиска проектов и начало создания проекта | Всем; создание требует входа |
| `/projects` | Фильтрация проектов, рекомендации и подача заявок | Поиск доступен всем; рекомендации и заявки требуют входа |
| `/signup` | Регистрация аккаунта | Всем |
| `/signin` | Вход | Всем |
| `/profile` | Управление навыками, уровнями владения и ссылками на соцсети; просмотр заявок | Пользователям после входа |
| `/my-projects` | Проекты, которыми вы руководите или в которых участвуете | Пользователям после входа |
| `/my-projects/{teamId}` | Позиции и участники команды; управление заявками для капитана | Участникам проекта |
| `/admin` | Включение и отключение навыков и категорий позиций | Администраторам |

Основной сценарий работы:

1. Зарегистрируйтесь: укажите email, полное имя и пароль длиной 15–128 символов
   без пробельных символов. Затем войдите в аккаунт.
2. Добавьте в профиль навыки и уровни владения ими.
3. Отфильтруйте проекты по навыкам или нажмите **Find matches** для рекомендаций.
4. Подайте заявку на свободную позицию, при желании добавив сопроводительное письмо.
5. Для создания своей команды укажите проект, добавьте позиции и требования
   к навыкам вручную или через **Suggest Team (AI)**, проверьте результат
   и опубликуйте проект.
6. Откройте проект в **My projects**, чтобы рассмотреть заявки, принять
   или отклонить кандидатов. Сравнение кандидатов с помощью ИИ доступно,
   когда на позицию есть ожидающие решения заявки, доступные для принятия.

В профиле также можно выбрать акцентный цвет. Эта настройка и выбранные фильтры
навыков сохраняются в браузере. На сервере отдельно работает кеш справочника.

### Демоаккаунты

Пароль всех новых аккаунтов, созданных сидерами: `CandidateDemo2026!`.

| Аккаунт | Email |
| --- | --- |
| Капитан | `captain.candidate-demo@example.com` |
| Кандидаты на серверную разработку | `nora.candidate-demo@example.com`, `sam.candidate-demo@example.com`, `lina.candidate-demo@example.com`, `leo.candidate-demo@example.com` |
| Кандидаты на клиентскую разработку | `maya.candidate-demo@example.com`, `ethan.candidate-demo@example.com`, `quinn.candidate-demo@example.com`, `robin.candidate-demo@example.com` |

Для демонстрации сравнения кандидатов войдите как капитан, откройте **My projects**
и выберите **Campus Planner — Candidate Demo**.
Перед использованием функций ИИ настройте ключ API Groq.

### Доступ администратора

Новые и демонстрационные аккаунты получают роль `user`. Чтобы выдать права
администратора зарегистрированному аккаунту, откройте сеанс работы с базой:

```bash
docker compose exec postgres sh -c 'psql --username="$POSTGRES_USER" --dbname="$POSTGRES_DB"'
```

Замените email из примера на адрес нужного аккаунта и выполните:

```sql
UPDATE users SET role = 'admin' WHERE lower(email) = 'your-email@example.com';
```

Выйдите из `psql` командой `\q`, обновите сайт и откройте `/admin`.

## Тесты

Для запуска всех тестов:

```bash
docker compose -f compose.test.yaml up -d --wait
dotnet test SkillIssue.slnx
docker compose -f compose.test.yaml down
```

Docker автоматически создаёт отдельную тестовую базу. После остановки контейнера
её данные удаляются.

## Структура проекта

- `Http/` — сервер, контекст запроса, маршрутизация, middleware и обработчики страниц.
- `Modules/` — пользователи, команды, администрирование, репозитории,
  валидаторы и работа с ИИ.
- `Templates/` — HTML-шаблоны и шаблонизатор; `Generator/` создаёт типизированные
  данные шаблонов при сборке.
- `static/` — CSS, JavaScript, шрифты и иконки.
- `sql/` — схема, миграции, функции, процедуры и начальные данные.
- `Tests/` — проекты юнит-тестов и интеграционных тестов.
