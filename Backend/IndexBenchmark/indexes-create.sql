-- После: те же индексы, что создают миграции
CREATE INDEX IF NOT EXISTS ix_departments_parent_id ON departments USING btree (parent_id);
CREATE INDEX IF NOT EXISTS ix_departments_path ON departments USING gist (path);
CREATE INDEX IF NOT EXISTS ix_departments_name_trgm ON departments USING gin (name gin_trgm_ops);
CREATE INDEX IF NOT EXISTS "IX_department_locations_location_id" ON department_locations USING btree (location_id);
CREATE INDEX IF NOT EXISTS ix_department_locations_location_active ON department_locations USING btree (location_id) WHERE is_deleted = false;
-- VACUUM обновляет visibility map, без неё Index Only Scan ходит в таблицу (Heap Fetches)
VACUUM ANALYZE;
