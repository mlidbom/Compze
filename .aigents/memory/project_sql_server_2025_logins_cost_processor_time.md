---
name: project_sql_server_2025_logins_cost_processor_time
description: "On SQL Server 2025 each SQL-authenticated login costs the server ~144 ms of processor time (PBKDF2), Windows logins 2.4 ms; it was about two-thirds of SQL Server's processor time in Compze's MsSql suite (2026-12-08)"
metadata:
  node_type: memory
  type: project
  originSessionId: 0998c4a1-adb7-454e-8777-5abd0778ed70
  modified: 2026-12-08T10:01:24.584Z
---

Measured on threadripper 2026-12-08 (haigent sql-server-login-cost, topic 5cafb21411a1440596f99b54519a8a21): SQL Server
2025 checks a SQL login's password with PBKDF2, 100,000 rounds of SHA-512, at every login. One login with `sa` cost the
server 144 ms of processor time on an idle threadripper; a Windows-authentication login 2.4 ms.

- **In Compze's MsSql suite** (warm, one run each): 102 s, 556 logins, 383 s of SQL Server processor time with `sa`;
  95 s, 582 logins, 129 s with Windows authentication. So about two-thirds of SQL Server's load was logging in, and
  without it SQL Server's load is close to MySQL's (145 s).
- **Not avoidable on the server:** a login given a version 2 (single-pass) hash cost the same, and SQL Server 2025
  converted it to PBKDF2 at its first login.
- **Windows authentication through the DbPool service is a code change:** the lent connection string follows the
  service's master string, the service runs as LocalSystem (not sysadmin), and this machine's runs borrow from
  threadripper's service, where Windows authentication fails.

**How to apply:** when SQL Server looks expensive in a measurement, count its logins (`Logins/sec` in
`sys.dm_os_performance_counters`) before blaming its per-statement cost. Related: [[project_test_database_servers_on_threadripper]].
