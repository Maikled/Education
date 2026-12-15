-- Baseline: убрать проверяемые индексы
DROP INDEX IF EXISTS ix_departments_parent_id;
DROP INDEX IF EXISTS ix_departments_path;
DROP INDEX IF EXISTS ix_departments_name_trgm;
DROP INDEX IF EXISTS "IX_department_locations_location_id";
DROP INDEX IF EXISTS ix_department_locations_location_active;
VACUUM ANALYZE;
