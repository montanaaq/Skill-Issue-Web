#!/usr/bin/env bash
set +x
set -euo pipefail

psql --no-psqlrc --no-password --set=ON_ERROR_STOP=1 \
    --username="$POSTGRES_USER" --dbname="$POSTGRES_DB" --file=/sql/schema.sql

bash /sql/update.sh

psql --no-psqlrc --no-password --set=ON_ERROR_STOP=1 \
    --username="$POSTGRES_USER" --dbname="$POSTGRES_DB" --file=/sql/seeder/seed-skills.sql
