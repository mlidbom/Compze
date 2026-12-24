#!/usr/bin/env bash
# Has the PostgreSQL that DbPool's action start-dbpool-service has started log what the cause of a flake shows in. With
# log_lock_waits on, a wait past deadlock_timeout (one second) identifies the lock holder in the server log. A slow
# statement also logs its SQL and duration even when it waited for no lock. psql reaches the server through the environment
# variables that the action sets, PGHOST, PGUSER and PGPASSWORD.
set -e

psql -X -q -v ON_ERROR_STOP=1 \
  -c "ALTER SYSTEM SET log_lock_waits = on" \
  -c "ALTER SYSTEM SET log_min_duration_statement = '1s'"
psql -X -q -v ON_ERROR_STOP=1 -c "SELECT pg_reload_conf()"
# The server rereads its configuration shortly after the reload has been requested.
for _ in $(seq 1 30); do
  settings=$(psql -X -Atc "SELECT current_setting('log_lock_waits') || ' ' || current_setting('log_min_duration_statement')")
  if [ "$settings" = "on 1s" ]; then
    echo "PostgreSQL log_lock_waits = on, log_min_duration_statement = 1s"
    exit 0
  fi
  sleep 1
done
echo "::error::PostgreSQL still has log_lock_waits and log_min_duration_statement at '$settings' 30 seconds after the reload."
exit 1
