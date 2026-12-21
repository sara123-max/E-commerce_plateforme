-- Loads the demo data (seed_data.sql) into an EMPTY tunishop_dev database.
--
-- Order:
--   1. Create the empty database tunishop_dev.
--   2. Create the tables:  dotnet ef database update --project src/Infrastructure --startup-project src/Web
--      (run in -E-commerce-backend; do NOT start the app before step 3).
--   3. From the E-commerce_plateforme folder:
--        psql -U postgres -d tunishop_dev -v ON_ERROR_STOP=1 -f database/import_seed.sql
--
-- Needs psql 17.6 or newer (the dump uses \restrict) and a superuser such as "postgres".

-- Load the rows without firing triggers (foreign key checks and the audit-log
-- protection) while the tables fill up in dump order. Only for this session.
SET session_replication_role = replica;

-- Step 2 already wrote the migration list; the dump writes the same list again.
TRUNCATE "__EFMigrationsHistory";

\ir seed_data.sql

SET session_replication_role = DEFAULT;
