#!/usr/bin/env bash
# A flake hunt restarts the server between its runs, and each run needs it ready for DbPool on localhost.
set -e

if [ "$1" = "--drop-pool-databases" ]; then
  sudo -u postgres psql -X -q -v ON_ERROR_STOP=1 <<'SQL'
    SELECT format('DROP DATABASE %I WITH (FORCE)', datname)
    FROM pg_database WHERE starts_with(datname, 'compze_dbpool_')
    \gexec
SQL
fi

sudo systemctl restart postgresql.service
export PGPASSWORD='Development!1'
psql -X -h localhost -U postgres -v ON_ERROR_STOP=1 \
  -c "SELECT version()" -c "SHOW log_lock_waits" -c "SHOW log_min_duration_statement"
max_connections=$(psql -X -h localhost -U postgres -Atc "SHOW max_connections")
echo "PostgreSQL max_connections = $max_connections"
test "$max_connections" = 2000
