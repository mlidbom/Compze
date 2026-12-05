#!/usr/bin/env bash
# Starts the DbPool service that the PostgreSQL, MySQL and SQL Server tests reserve their databases from: at port 7531 of this
# machine, since no test project's CompzeDbPoolService names another in CI. It owns the server of each engine the combinations in
# src/TestUsingPluggableComponentCombinations name, in the job's service containers, and runs in the background until the job ends
# or stop-dbpool-service.sh stops it. It logs to $RUNNER_TEMP/dbpool-service.log, appending, so a log of every start survives.
#
# Usage: start-dbpool-service.sh <configuration>, the configuration Compze.DbPool.Service was built in, such as Debug.
set -e
configuration="$1"

combinations=src/TestUsingPluggableComponentCombinations
instances=""
if grep -q '^PgSql:' "$combinations"; then instances="$instances\"PostgreSql\": \"Host=localhost;Database=postgres;Username=postgres;Password=Development!1;\", "; fi
if grep -q '^MySql:' "$combinations"; then instances="$instances\"MySql\": \"Server=localhost;Database=mysql;Uid=root;Pwd=Development!1;\", "; fi
if grep -q '^MsSql:' "$combinations"; then instances="$instances\"MicrosoftSql\": \"Data Source=localhost;Initial Catalog=master;User Id=sa;Password=Development!1;TrustServerCertificate=True;\", "; fi
if [ -z "$instances" ]; then
  echo "The combinations name no SQL server: no DbPool service is needed."
  exit 0
fi

printf '{ %s"ListenOn": "127.0.0.1", "RegistryServerPort": 7531 }\n' "$instances" > "$RUNNER_TEMP/dbpool-service.json"
nohup dotnet "src/Compze.DbPool.Service/bin/$configuration/net11.0/Compze.DbPool.Service.dll" run --configuration "$RUNNER_TEMP/dbpool-service.json" >> "$RUNNER_TEMP/dbpool-service.log" 2>&1 &
echo $! > "$RUNNER_TEMP/dbpool-service.pid"
for attempt in $(seq 1 120); do
  if (echo > /dev/tcp/127.0.0.1/7531) 2>/dev/null; then exit 0; fi
  sleep 0.5
done
echo "The DbPool service took no connections within 60 seconds. Its log:"
cat "$RUNNER_TEMP/dbpool-service.log"
exit 1
