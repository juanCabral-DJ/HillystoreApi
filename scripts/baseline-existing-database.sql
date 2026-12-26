-- Adopta las migraciones de EF Core en una base creada antes con EnsureCreated.
-- Haz un respaldo (pg_dump) antes. Ejecutar una sola vez con:
--   psql -v ON_ERROR_STOP=1 -d hillystoredb -f scripts/baseline-existing-database.sql
-- No borra ni modifica datos. Es seguro repetirlo.
BEGIN;

-- Columna añadida al modelo después de las primeras instalaciones
ALTER TABLE categories ADD COLUMN IF NOT EXISTS image_url character varying(500);

CREATE TABLE IF NOT EXISTS "__EFMigrationsHistory" (
    "MigrationId" character varying(150) NOT NULL,
    "ProductVersion" character varying(32) NOT NULL,
    CONSTRAINT "PK___EFMigrationsHistory" PRIMARY KEY ("MigrationId")
);

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261224025742_InitialCreate', '8.0.8')
ON CONFLICT DO NOTHING;

COMMIT;
