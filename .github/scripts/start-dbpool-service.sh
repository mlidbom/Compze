#!/usr/bin/env bash
# Starts the DbPool service that the PostgreSQL, MySQL and SQL Server tests reserve their databases from: at port 7531 of this
# machine, since no test project's CompzeDbPoolService names another in CI. It owns the server of each engine the combinations in
# src/TestUsingPluggableComponentCombinations name, and runs in the background until the job ends or stop-dbpool-service.sh stops
# it. It logs to $RUNNER_TEMP/dbpool-service.log, appending, so a log of every start survives.
#
# It reaches each server by the master connection string the environment variable DbPool's own commands read names, such as
# COMPOSABLE_MSSQL_DATABASE_POOL_MASTER_CONNECTIONSTRING, or else by that of the Linux jobs' service containers. On Windows, the
# SQL Server is the LocalDB that the job's own account owns (.github/actions/sql-server-on-windows), so the service lends the
# tests Windows logins: a password login costs SQL Server 2025 about 144 ms of processor time, a Windows login about 2.4 ms (the
# service's README).
#
# The service is the tool Compze.DbPool.Service, at the version .config/dotnet-tools.json names: Compze builds no DbPool. It runs
# from the tool's package, not through dotnet tool run, which would run it in a child process of its own, out of reach of the
# process id that stop-dbpool-service.sh stops.
#
# Usage: start-dbpool-service.sh
set -e

# A JSON string of its argument: a SQL Server's data source, such as (localdb)\MSSQLLocalDB, may hold a backslash.
json_string() {
  local text=${1//\\/\\\\}
  printf '"%s"' "${text//\"/\\\"}"
}

combinations=src/TestUsingPluggableComponentCombinations
properties=""
if grep -q '^PgSql:' "$combinations"; then
  properties="$properties\"PostgreSql\": $(json_string "${COMPOSABLE_PGSQL_DATABASE_POOL_MASTER_CONNECTIONSTRING:-Host=localhost;Database=postgres;Username=postgres;Password=Development!1;}"), "
fi
if grep -q '^MySql:' "$combinations"; then
  properties="$properties\"MySql\": $(json_string "${COMPOSABLE_MYSQL_DATABASE_POOL_MASTER_CONNECTIONSTRING:-Server=localhost;Database=mysql;Uid=root;Pwd=Development!1;}"), "
fi
if grep -q '^MsSql:' "$combinations"; then
  properties="$properties\"MicrosoftSql\": $(json_string "${COMPOSABLE_MSSQL_DATABASE_POOL_MASTER_CONNECTIONSTRING:-Data Source=localhost;Initial Catalog=master;User Id=sa;Password=Development!1;TrustServerCertificate=True;}"), "
  if [ "$RUNNER_OS" = Windows ]; then
    properties="$properties\"MicrosoftSqlWindowsAuthenticationOnThisMachine\": true, "
    # LocalDB creates a database whose files CREATE DATABASE doesn't name in its account's profile folder, on C:, the runner's
    # operating-system disk, whose writes took 4 to 23 ms on average against under 1 ms on D:. As the tests started, creating
    # eight databases there took up to 21 s, and in three jobs of 2026-12-09 no database was ready within the service's 30 s.
    database_folder=$(cygpath -w "$RUNNER_TEMP/CompzeDbPoolSqlServerDatabases")
    mkdir -p "$RUNNER_TEMP/CompzeDbPoolSqlServerDatabases"
    properties="$properties\"MicrosoftSqlDatabaseFolder\": $(json_string "$database_folder"), "
  fi
fi
if [ -z "$properties" ]; then
  echo "The combinations name no SQL server: no DbPool service is needed."
  exit 0
fi

dotnet tool restore > /dev/null
version=$(dotnet tool list --local | awk '$1 == "compze.dbpool.service" { print $2 }')
program=$(ls "${NUGET_PACKAGES:-$HOME/.nuget/packages}/compze.dbpool.service/$version/tools/"*/any/Compze.DbPool.Service.dll | head -n 1)
echo "The DbPool service $version: $program"

printf '{ %s"ListenOn": "127.0.0.1", "Port": 7531 }\n' "$properties" > "$RUNNER_TEMP/dbpool-service.json"
nohup dotnet "$program" run --configuration "$RUNNER_TEMP/dbpool-service.json" >> "$RUNNER_TEMP/dbpool-service.log" 2>&1 &
echo $! > "$RUNNER_TEMP/dbpool-service.pid"
for attempt in $(seq 1 120); do
  if (echo > /dev/tcp/127.0.0.1/7531) 2>/dev/null; then exit 0; fi
  sleep 0.5
done
echo "The DbPool service took no connections within 60 seconds. Its log:"
cat "$RUNNER_TEMP/dbpool-service.log"
exit 1
