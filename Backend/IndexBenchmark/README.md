# Индексы DirectoryService: планы запросов до и после

Замеры `EXPLAIN (ANALYZE, BUFFERS)` для эндпоинтов, ради которых добавлены индексы
(миграции `AddDepartmentTree`, `DepartmentSearchIndexes` и `LocationActiveDepartmentsIndex`).

**Стенд:** PostgreSQL 18 (Docker), отдельная база `directory_service_bench`, все миграции применены.
**Данные** ([seed.sql](seed.sql)): 111 110 подразделений (10 корней × 10 детей, глубина 0–4, 2% мягко удалены),
2 000 локаций, 221 525 связей подразделение–локация (неравномерно: от 24 до 16 402 подразделений на локацию).
**Методика:** «до» — проверяемые индексы удалены ([indexes-drop.sql](indexes-drop.sql)), «после» — созданы
([indexes-create.sql](indexes-create.sql)); после каждого шага `ANALYZE`, запросы прогоняются дважды, берётся второй
(тёплый кэш) прогон. Основные цифры сняты с `jit = off`, чтобы сравнивать именно работу планов (про JIT — ниже).
SQL запросов взят один в один из `DepartmentReadRepository` / `LocationReadRepository` ([explain.sql](explain.sql)).
Полные планы: [plans/](plans/).

## Итог

| Endpoint | Запрос | План до | План после | Индекс |
|---|---|---|---|---|
| `GET /departments/{id}/children` | `path <@ p.path AND depth = p.depth + 1` + LATERAL `count(*) WHERE parent_id = d.Id` | Hash Join с **Seq Scan** по 109 тыс. строк + **Seq Scan** на каждого из 10 детей для `children_count`<br>**58.7 ms** | **Bitmap Index Scan** `ix_departments_path` (111 строк поддерева) + **Bitmap Index Scan** `ix_departments_parent_id` ×10<br>**0.41 ms** (~140×) | `GIST(path)` + `btree(parent_id)` |
| ↳ то же, `WHERE parent_id = …` | `ExistChildrenAsync`, `children_count` | **Seq Scan**, 109 тыс. строк<br>**4.5 ms** | **Bitmap Index Scan** `ix_departments_parent_id`<br>**0.02 ms** (~250×) | `btree(parent_id)` |
| `GET /departments/{id}/ancestors` | `d.path @> n.path` | **Parallel Seq Scan** по всей таблице + Seq Scan на каждого предка для `children_count`<br>**33.8 ms** | **Bitmap Index Scan** `ix_departments_path` (5 строк) + `ix_departments_parent_id` ×4<br>**0.11 ms** (~320×) | `GIST(path)` |
| `GET /departments/tree/search` (селективный, 11 совпадений) | `name ILIKE '%r3-7-2-5%'` + цепочка предков через `@>` | **Parallel Seq Scan** для поиска + Nested Loop по Materialize всей таблицы (109 тыс. × 11) + Seq Scan на каждый узел для `children_count`<br>**465.9 ms** | **Bitmap Index Scan** `ix_departments_name_trgm` (210 кандидатов, 199 отброшено recheck) → `ix_departments_path` → `ix_departments_parent_id`<br>**1.73 ms** (~270×) | `gin_trgm(name)` + `GIST(path)` + `btree(parent_id)` |
| `GET /departments/tree/search` (широкий, ~10% строк) | `name ILIKE '%аналит%'` | Index Scan `IX_departments_name` (порядок `ORDER BY name`, LIMIT 20) + Materialize всей таблицы ×20 + Seq Scan ×98<br>**770.4 ms** | тот же Index Scan по `IX_departments_name` (trgm-индекс не нужен — планировщику выгоднее идти по порядку name), дальше `ix_departments_path` + `ix_departments_parent_id`<br>**1.03 ms** (~750×) | выигрыш даёт `GIST(path)` + `btree(parent_id)` |
| `GET /locations/top` — прежний запрос | `LEFT JOIN … GROUP BY l.Id, l.name, l."Address" ORDER BY count DESC LIMIT 10` | Hash Right Join + **Seq Scan** `department_locations` (221 тыс.) + HashAggregate<br>**52.2 ms** | **тот же план**, индекс не используется<br>**49.9 ms** | `btree(location_id)` — **не помогает этому запросу** |
| `GET /locations/top` — текущий запрос | сначала `GROUP BY location_id` по связям, потом `LEFT JOIN locations` | **Seq Scan** `department_locations` + HashAggregate<br>**25.7 ms** | **Parallel Index Only Scan** `ix_department_locations_location_active`, `Heap Fetches: 0`<br>**7.9 ms** (~6.6× от прежнего) | частичный `btree(location_id) WHERE is_deleted = false` |

## Выводы

1. **`GIST(path)` и `btree(parent_id)` дают основной выигрыш.** Без них каждый запрос дерева сканирует всю таблицу,
   а LATERAL-подзапрос `children_count` повторяет полный скан *для каждой строки результата* — поэтому поиск
   деградировал до сотен миллисекунд. С индексами все запросы дерева укладываются в 0.1–2 ms. Ускорения для запросов меньше миллисекунды между прогонами плавают в разы — важен порядок, а не точный множитель.
2. **`children` фактически работает не через `parent_id`, а через `path <@` + `depth`.** `btree(parent_id)` здесь
   ускоряет подсчёт детей (`children_count`), а сам выбор детей идёт по GIST. Запрос вида `WHERE parent_id = …`
   (строка 1b) тоже быстрый — если перевести эндпоинт на него, он станет ещё проще.
3. **`gin_trgm(name)` работает только для селективного поиска** (и только когда в строке поиска ≥ 3 символа).
   Для частых подстрок планировщик выбирает обход btree `IX_departments_name` в порядке `ORDER BY name` и
   останавливается на `LIMIT` — это правильное решение, и так тоже быстро.
4. **`btree(location_id)` не ускоряет прежний `/locations/top`:** запрос агрегирует *все* связи (и группирует
   по jsonb-колонке `Address`), последовательное чтение дешевле индексного. Этот индекс оставлен для FK-проверок
   при физическом удалении локации — там участвуют и soft-deleted строки.

   **Сделано:** `GetTopLocationsAsync` переписан — связи сначала агрегируются по `location_id`, потом
   джойнятся к локациям; добавлен частичный индекс `ix_department_locations_location_active`
   (`location_id WHERE is_deleted = false`, миграция `LocationActiveDepartmentsIndex`). Подсчёт идёт
   Index Only Scan без чтения таблицы: **7.9 ms вместо ~50 ms**. Тот же индекс используется CTE
   `department_counts` в `GetLocationsAsync`.

   Index Only Scan работает без обращений к таблице, пока visibility map актуальна (её поддерживает autovacuum).
   При частых изменениях `department_locations` в плане появятся `Heap Fetches`, и выигрыш будет меньше.

## JIT: почему с настройками по умолчанию поиск всё ещё ~70–120 ms

С `jit = on` (значение по умолчанию в PostgreSQL) те же запросы после индексов дают:
`/tree/search` — **124 ms** и **70 ms**, хотя сам план выполняется за 2–3 ms
([plans/after-jit-on.txt](plans/after-jit-on.txt)). Остальное — компиляция JIT
(`Timing: … Total 114 ms`). JIT включается из-за завышенной оценки стоимости: для `path @> m.path`
планировщик ожидает ~1 090 строк вместо ~5 (у GIST по `ltree` нет точной статистики селективности),
и суммарная стоимость переваливает за `jit_above_cost` (100 000).

**Сделано:** JIT отключён для всех подключений приложения. `AddInfrastructurePostgresServices` дописывает
`Options=-c jit=off` в строку подключения (EF Core и Dapper), если там ещё не задан `jit`. Проверено:
`SHOW jit` в такой сессии возвращает `off`. Настройки сервера и `appsettings` не менялись. Для OLTP-сервиса
с короткими запросами отключение JIT — обычная практика.

## Как воспроизвести

```powershell
docker exec postgres psql -U postgres -c "CREATE DATABASE directory_service_bench"
```

```powershell
dotnet ef database update -p DirectoryService/Infrastructure.Postgres -s DirectoryService/Web --connection "Host=localhost;Port=5434;Database=directory_service_bench;Username=postgres;Password=<пароль>"
```

Скрипты копируются в контейнер, чтобы PowerShell 5.1 не испортил кириллицу при передаче через pipe:

```powershell
docker cp IndexBenchmark postgres:/bench
```

```powershell
docker exec postgres psql -U postgres -d directory_service_bench -q -f /bench/seed.sql
```

```powershell
docker exec postgres psql -U postgres -d directory_service_bench -q -f /bench/indexes-drop.sql
```

```powershell
docker exec -e PGOPTIONS=-cjit=off postgres psql -U postgres -d directory_service_bench -q -f /bench/explain.sql
```

```powershell
docker exec postgres psql -U postgres -d directory_service_bench -q -f /bench/indexes-create.sql
```

```powershell
docker exec -e PGOPTIONS=-cjit=off postgres psql -U postgres -d directory_service_bench -q -f /bench/explain.sql
```

Команды выполняются из папки `Backend`. `dotnet ef` из этой папки упрётся в `global.json` (SDK 10.0.401) —
либо установи его, либо запусти команду из любой папки вне `Backend` с абсолютными путями к проектам.
