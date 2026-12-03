# Сервис заметок

Небольшая система для личных заметок. Пользователь создаёт заметки с заголовком, текстом и тегами, ищет по тексту и тегам, а также выгружает всё в Markdown.

В первой версии был один сервис на ASP.NET Core с данными в памяти. Для финальной контрольной точки я разделила его на три сервиса и добавила PostgreSQL. Старый одиночный `Program.cs` и `Dockerfile` в корне больше не используются, весь код лежит в `services/`.

## Что делает система

Минимальный сценарий:

1. Пользователь открывает список заметок.
2. Создаёт заметку «План на неделю» с тегами `работа` и `планы`.
3. Ищет заметки по слову «API».
4. Смотрит заметки с тегом `идеи`.
5. Выгружает все заметки в Markdown.

## Сервисы

| Сервис | Порт | Ответственность |
|---|---:|---|
| `notes-api` | 8091 | Основной сервис: заметки, теги, CRUD, хранение в PostgreSQL |
| `search-api` | 8092 | Поиск по заголовку, тексту и тегам. Данные получает у `notes-api` по HTTP |
| `export-api` | 8093 | Экспорт в Markdown и JSON. Данные получает у `notes-api` по HTTP |
| `db` | 5432 внутри сети | PostgreSQL 16, том `db_data` |

`search-api` и `export-api` не ходят в базу напрямую. Они обращаются к `notes-api`, поэтому взаимодействие сервисов видно в Docker-сети.

## Архитектура C4

Подробная схема лежит в `docs/architecture.drawio`, экспорт — `docs/architecture.png`.

### Context

Пользователь работает с системой личных заметок. Система хранит данные в PostgreSQL. Внешних интеграций нет.

### Container

- `notes-api` — ASP.NET Core Web API, работает с PostgreSQL через Npgsql.
- `search-api` — ASP.NET Core Web API, ищет по данным `notes-api`.
- `export-api` — ASP.NET Core Web API, формирует Markdown/JSON по данным `notes-api`.
- `db` — PostgreSQL 16 с томом `db_data`.

Связи:

- пользователь → `notes-api`, `search-api`, `export-api` по HTTP;
- `notes-api` → `db` по протоколу PostgreSQL;
- `search-api` → `notes-api` по HTTP;
- `export-api` → `notes-api` по HTTP.

### Component

`notes-api`:

- endpoints `/notes`, `/notes/{id}`;
- слой работы с PostgreSQL;
- хранение тегов в `TEXT[]`.

`search-api`:

- HTTP-клиент к `notes-api`;
- поиск по заголовку, тексту и тегам;
- короткий фрагмент текста в результате.

`export-api`:

- HTTP-клиент к `notes-api`;
- сборка Markdown;
- экспорт одной заметки или всех заметок.

## Запуск

Нужен Docker Desktop или Docker Engine с Docker Compose.

```bash
copy .env.example .env
docker compose up --build -d
docker compose ps
```

После запуска:

- `notes-api` — http://localhost:8091
- `search-api` — http://localhost:8092
- `export-api` — http://localhost:8093

Проверка:

```bash
curl http://localhost:8091/health
curl http://localhost:8091/notes
curl "http://localhost:8092/search?q=API"
curl http://localhost:8093/export/markdown
```

## Примеры запросов

Создать заметку:

```bash
curl -X POST http://localhost:8091/notes \
  -H "Content-Type: application/json" \
  -d "{\"title\":\"Список дел\",\"body\":\"Проверить API и дописать README\",\"tags\":[\"работа\",\"планы\"]}"
```

Обновить заметку:

```bash
curl -X PUT http://localhost:8091/notes/1 \
  -H "Content-Type: application/json" \
  -d "{\"title\":\"План на неделю\",\"body\":\"Созвон, макеты, задачи по API\",\"tags\":[\"работа\",\"планы\"]}"
```

Поиск по тегу:

```bash
curl http://localhost:8092/search/tag/идеи
```

Экспорт одной заметки:

```bash
curl http://localhost:8093/export/note/2
```

Готовые запросы также лежат в `examples/requests.http` и `examples/curl.sh`.

## Проверка сохранения данных

Данные PostgreSQL лежат в именованном томе `db_data`. После перезапуска контейнеров они остаются:

```bash
docker compose restart
curl http://localhost:8091/notes
```

Полностью остановить систему:

```bash
docker compose down
```

Удалить и контейнеры, и данные:

```bash
docker compose down -v
```

`down -v` удаляет том `db_data`, используйте его только если нужно начать с чистого листа.

## Структура проекта

```text
notes-service/
  docker-compose.yml
  .env.example
  db/
    init.sql
  services/
    notes-api/
      NotesApi.csproj
      Program.cs
      Dockerfile
    search-api/
      SearchApi.csproj
      Program.cs
      Dockerfile
    export-api/
      ExportApi.csproj
      Program.cs
      Dockerfile
  docs/
    architecture.drawio
    architecture.png
    demo-output.txt
  examples/
    requests.http
    curl.sh
```

## Технологии

- C# / .NET 8
- ASP.NET Core Minimal API
- PostgreSQL 16
- Npgsql
- Docker, Docker Compose

## Вывод проверки

Текстовый вывод запуска и проверки API лежит в `docs/demo-output.txt`. Там же команды `docker compose ps`, ответы `curl` и проверка сохранения данных после перезапуска.
