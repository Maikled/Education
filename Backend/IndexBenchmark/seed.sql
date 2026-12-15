-- Тестовые данные для замеров индексов.
-- Запускать на ОТДЕЛЬНОЙ базе после `dotnet ef database update` (все миграции).
-- Дерево: 10 корней, у каждого узла 10 детей, глубина 0..4 → 111 110 подразделений.
-- 2 000 локаций, у каждого подразделения 1–3 локации (распределение неравномерное).

TRUNCATE department_positions, department_locations, departments, locations, positions;

SELECT setseed(0.42);

-- Корни
INSERT INTO departments ("Id", name, slug, path, parent_id, depth, created_at, is_deleted)
SELECT gen_random_uuid(),
       'Root ' || i,
       'r' || i,
       ('r' || i)::ltree,
       NULL, 0, now(), false
FROM generate_series(1, 10) AS i;

-- Уровни 1..4: у каждого узла предыдущего уровня 10 детей
DO $$
DECLARE
    lvl int;
    words text[] := ARRAY['Продажи','Маркетинг','Финансы','Логистика','Разработка',
                          'Поддержка','Закупки','Аналитика','Безопасность','Кадры'];
BEGIN
    FOR lvl IN 1..4 LOOP
        INSERT INTO departments ("Id", name, slug, path, parent_id, depth, created_at, is_deleted)
        SELECT gen_random_uuid(),
               words[1 + (abs(hashtext(p."Id"::text || c)) % 10)] || ' ' || p.slug || '-' || c,
               p.slug || '-' || c,
               p.path || (p.slug || '-' || c)::ltree,
               p."Id", lvl, now(), false
        FROM departments p
        CROSS JOIN generate_series(1, 10) AS c
        WHERE p.depth = lvl - 1;
    END LOOP;
END $$;

-- 2% подразделений мягко удалены
UPDATE departments SET is_deleted = true, deleted_at = now()
WHERE depth = 4 AND random() < 0.02;

-- Локации
INSERT INTO locations ("Id", name, "Address", created_at, is_deleted)
SELECT gen_random_uuid(),
       'Location ' || i,
       jsonb_build_object('country','RU','state','State','city','City ' || (i % 100),
                          'street','Street ' || i,'building_number', i::text),
       now(), false
FROM generate_series(1, 2000) AS i;

-- Связи: 1–3 локации на подразделение, популярные локации встречаются чаще (power-law)
WITH loc AS (
    SELECT "Id", row_number() OVER (ORDER BY name) AS rn FROM locations
),
pairs AS (
    SELECT DISTINCT d."Id" AS department_id, l."Id" AS location_id
    FROM departments d
    CROSS JOIN LATERAL (
        SELECT 1 + floor(2000 * power(random(), 3))::int AS rn
        FROM generate_series(1, 1 + (abs(hashtext(d."Id"::text)) % 3)) AS k
        WHERE d."Id" IS NOT NULL -- ссылка на d, чтобы random() считался для каждой строки
    ) r
    JOIN loc l ON l.rn = r.rn
)
INSERT INTO department_locations ("Id", department_id, location_id, is_primary, is_deleted)
SELECT gen_random_uuid(), department_id, location_id, false, false
FROM pairs;

ANALYZE;

SELECT (SELECT count(*) FROM departments)          AS departments,
       (SELECT count(*) FROM locations)            AS locations,
       (SELECT count(*) FROM department_locations) AS department_locations;
