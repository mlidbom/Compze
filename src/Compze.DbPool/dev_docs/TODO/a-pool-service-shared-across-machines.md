# One DbPool service for the LAN

Two machines can currently reserve the same database and reset it under each other's tests. Move reservations
and resets into one Tessaging endpoint for the LAN. Initially it manages at most one instance each of PostgreSQL,
MySQL and SQL Server, wherever they run.

**Test setup.** Upgrade the provider package and configure one service address. The first
reservation goes over the network and returns a connection string for direct SQL access. Disposal returns
all reservations in one call. An outage prevents new reservations. Measure the cost in a full test run
before switching the shared servers.

**Ownership.** The service takes an exclusive lock on each SQL instance and records reservations there before
replying. A second service cannot take over a live owner's databases. A restarted service can honor existing
reservations. After expiry, retire the physical database name so a suspended test cannot wake up and write
into the next test's database.

**Deployment.** Give the service its own release cadence. Keep its sproj in Compze because DbPool uses
Tessaging and Compze's tests use DbPool. Proposed distribution is a Windows MSI through WinGet and a Linux
service package. Configure SQL connection strings in a file after installation and restart. Sending SQL
credentials requires authenticated, encrypted transport.

**Migration.** The service uses new database names and reclaims its own abandoned databases. Drop older
formats once their consumers are drained and prevented from reconnecting. A legacy test can still hold a
reservation between SQL connections.

Explicit renewal is open. Persistent named sandboxes and multiple instances per SQL engine can wait.
