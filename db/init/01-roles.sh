#!/bin/sh
# Creates the database roles. The postgres image runs this once, when it starts with an empty data
# volume (/docker-entrypoint-initdb.d), before the API applies the migrations. The tests run it in
# their database container too.
#
#   hr_owner     NOLOGIN  owns the database and every object the migrations create
#   hr_migrator  LOGIN    member of hr_owner; its sessions act as hr_owner (the API's migration step)
#   hr_app       NOLOGIN  the application's privileges, granted by the AddDatabaseRoles migration
#   hr_api       LOGIN    member of hr_app; the API's connection
#   hr_readonly  NOLOGIN  read-only access (granted by the migration); GRANT it to a login for reports
#
# POSTGRES_USER stays the superuser, for administration and backups.

psql -v ON_ERROR_STOP=1 --username "$POSTGRES_USER" --dbname "$POSTGRES_DB" \
    --set database="$POSTGRES_DB" \
    --set migrator_password="${DB_MIGRATOR_PASSWORD:?DB_MIGRATOR_PASSWORD is not set}" \
    --set api_password="${DB_API_PASSWORD:?DB_API_PASSWORD is not set}" <<'SQL'
CREATE ROLE hr_owner NOLOGIN;
CREATE ROLE hr_app NOLOGIN;
CREATE ROLE hr_readonly NOLOGIN;

CREATE ROLE hr_migrator LOGIN PASSWORD :'migrator_password' IN ROLE hr_owner;
-- Objects created by the migrations then belong to hr_owner, not to the login role.
ALTER ROLE hr_migrator SET role = 'hr_owner';

CREATE ROLE hr_api LOGIN PASSWORD :'api_password' IN ROLE hr_app;

-- The owner of the database also owns its public schema (pg_database_owner), so hr_owner may
-- create objects in it and decide who may connect.
ALTER DATABASE :"database" OWNER TO hr_owner;
SQL
