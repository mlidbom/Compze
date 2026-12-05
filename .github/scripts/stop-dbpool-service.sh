#!/usr/bin/env bash
# Stops the DbPool service start-dbpool-service.sh started, if it runs, and waits until its port is free: such as before a flake
# hunt drops the pool's databases and restarts their server, for each run to start from a fresh runner's state.
pid_file="$RUNNER_TEMP/dbpool-service.pid"
[ -f "$pid_file" ] || exit 0
kill "$(cat "$pid_file")" 2> /dev/null
rm -f "$pid_file"
for attempt in $(seq 1 60); do
  if ! (echo > /dev/tcp/127.0.0.1/7531) 2>/dev/null; then exit 0; fi
  sleep 0.5
done
echo "The DbPool service still took connections 30 seconds after it was stopped."
exit 1
