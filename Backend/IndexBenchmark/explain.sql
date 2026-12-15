-- EXPLAIN (ANALYZE, BUFFERS) для запросов эндпоинтов. SQL совпадает с
-- DepartmentReadRepository / LocationReadRepository, параметры подставлены через psql-переменные.
-- Запускать: psql -d directory_service_bench -f explain.sql

\pset pager off

-- Параметры: узел 2-го уровня (10 детей), лист 4-го уровня (4 предка)
SELECT "Id" AS parent_node FROM departments WHERE path = 'r3.r3-7.r3-7-2'::ltree \gset
SELECT "Id" AS leaf_node   FROM departments WHERE path = 'r3.r3-7.r3-7-2.r3-7-2-5.r3-7-2-5-9'::ltree \gset

\echo '=== 1a. GET /departments/{id}/children — запрос эндпоинта (path <@ + depth, LATERAL по parent_id)'
EXPLAIN (ANALYZE, BUFFERS)
SELECT d."Id", d.name, d.slug, d.path::text, d.parent_id, d.depth,
       c.children_count > 0 AS has_children, c.children_count
FROM departments p
JOIN departments d
    ON d.path <@ p.path
   AND d.depth = p.depth + 1
   AND d.is_deleted = false
LEFT JOIN LATERAL (
    SELECT COUNT(*)::int AS children_count
    FROM departments child
    WHERE child.parent_id = d."Id" AND child.is_deleted = false
) c ON true
WHERE p."Id" = :'parent_node' AND p.is_deleted = false
ORDER BY d.name;

\echo '=== 1b. WHERE parent_id = ... (как в ExistChildrenAsync / прямые дети)'
EXPLAIN (ANALYZE, BUFFERS)
SELECT "Id", name FROM departments
WHERE parent_id = :'parent_node' AND is_deleted = false;

\echo '=== 2. GET /departments/{id}/ancestors (path @>)'
EXPLAIN (ANALYZE, BUFFERS)
SELECT d."Id", d.name, d.slug, d.path::text, d.parent_id, d.depth,
       c.children_count > 0 AS has_children, c.children_count
FROM departments n
JOIN departments d
    ON d.path @> n.path
   AND d.path <> n.path
   AND d.is_deleted = false
LEFT JOIN LATERAL (
    SELECT COUNT(*)::int AS children_count
    FROM departments child
    WHERE child.parent_id = d."Id" AND child.is_deleted = false
) c ON true
WHERE n."Id" = :'leaf_node' AND n.is_deleted = false
ORDER BY d.depth;

\echo '=== 3a. GET /departments/tree/search — селективный поиск (~10 совпадений)'
EXPLAIN (ANALYZE, BUFFERS)
WITH matched AS (
    SELECT m."Id", m.name, m.path
    FROM departments m
    WHERE m.is_deleted = false
      AND m.name ILIKE '%' || 'r3-7-2-5' || '%'
    ORDER BY m.name, m."Id"
    LIMIT 20
)
SELECT m."Id" AS match_id, d."Id", d.name, d.path::text, d.depth, c.children_count
FROM matched m
JOIN departments d
    ON d.path @> m.path
   AND d.is_deleted = false
LEFT JOIN LATERAL (
    SELECT COUNT(*)::int AS children_count
    FROM departments child
    WHERE child.parent_id = d."Id" AND child.is_deleted = false
) c ON true
ORDER BY m.name, m."Id", d.depth;

\echo '=== 3b. GET /departments/tree/search — широкий поиск (~10% строк совпадает)'
EXPLAIN (ANALYZE, BUFFERS)
WITH matched AS (
    SELECT m."Id", m.name, m.path
    FROM departments m
    WHERE m.is_deleted = false
      AND m.name ILIKE '%' || 'аналит' || '%'
    ORDER BY m.name, m."Id"
    LIMIT 20
)
SELECT m."Id" AS match_id, d."Id", d.name, d.path::text, d.depth, c.children_count
FROM matched m
JOIN departments d
    ON d.path @> m.path
   AND d.is_deleted = false
LEFT JOIN LATERAL (
    SELECT COUNT(*)::int AS children_count
    FROM departments child
    WHERE child.parent_id = d."Id" AND child.is_deleted = false
) c ON true
ORDER BY m.name, m."Id", d.depth;

\echo '=== 4a. GET /locations/top — прежний запрос (join + group by по всем связям)'
EXPLAIN (ANALYZE, BUFFERS)
SELECT l."Id", l.name, l."Address", COUNT(dl."Id")::int AS department_count
FROM locations l
LEFT JOIN department_locations dl ON l."Id" = dl.location_id AND dl.is_deleted = false
WHERE l.is_deleted = false
GROUP BY l."Id", l.name, l."Address"
ORDER BY COUNT(dl."Id") DESC, l."Id"
LIMIT 10;

\echo '=== 4b. GET /locations/top — текущий запрос (сначала агрегация связей, потом join)'
EXPLAIN (ANALYZE, BUFFERS)
SELECT l."Id", l.name, l."Address", COALESCE(dc.cnt, 0) AS department_count
FROM locations l
LEFT JOIN (
    SELECT location_id, COUNT(*)::int AS cnt
    FROM department_locations
    WHERE is_deleted = false
    GROUP BY location_id
) dc ON dc.location_id = l."Id"
WHERE l.is_deleted = false
ORDER BY COALESCE(dc.cnt, 0) DESC, l."Id"
LIMIT 10;
