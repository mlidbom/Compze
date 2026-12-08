# Development Setup Guide

## Prerequisites

- **Visual Studio 2022**, **JetBrains Rider** or **Visual Studio Code**, 

### Database Servers
The tests run against database servers, through a DbPool service (below):
- Microsoft SQL Server
- PostgreSQL
- MySQL, which the tests use by default

## Initial Setup

### 1. Configure Test Database Combinations

In the root of the project:

1. **Optional**: Copy `TestUsingPluggableComponentCombinations.example` to `TestUsingPluggableComponentCombinations`
   - If you don't create this file, it will be automatically created from the example during the first build
   - **By default, tests run on MySQL,** with the Microsoft DI container, over named pipes and TCP.
2. Edit this file to configure which database servers the tests run against: uncomment the combinations you want

### 2. Open the Solution

Open `Compze.AllProjects.slnx` in Visual Studio 2022 or Rider.


### The DbPool service

The tests reserve their databases from a **DbPool service**: one process that owns the servers and lends their empty
databases to the test processes of every machine that uses it.

#### Running a service on this machine

Install the DbPool service, a .NET tool, and run it, as its [README](https://github.com/mlidbom/Compze.DbPool/blob/main/src/Compze.DbPool.Service/README.md)
says. DbPool's repository, [mlidbom/Compze.DbPool](https://github.com/mlidbom/Compze.DbPool), has the commands that start one from its build and
upgrade an installed one. An installed service owns the servers its configuration file names, as the README says. One that
DbPool's `C-Start-DbPoolService` starts from DbPool's build owns the servers these environment variables name, or this machine's
with the development credentials when they aren't set:

```
COMPOSABLE_MSSQL_DATABASE_POOL_MASTER_CONNECTIONSTRING   default: Data Source=localhost;Initial Catalog=master;Integrated Security=True;TrustServerCertificate=True;
COMPOSABLE_PGSQL_DATABASE_POOL_MASTER_CONNECTIONSTRING   default: Host=localhost;Database=postgres;Username=postgres;Password=Development!1;
COMPOSABLE_MYSQL_DATABASE_POOL_MASTER_CONNECTIONSTRING   default: Server=localhost;Database=mysql;Uid=root;Pwd=Development!1;
```

The servers want settings a production server doesn't have, which the service's
[README](https://github.com/mlidbom/Compze.DbPool/blob/main/src/Compze.DbPool.Service/README.md) explains: commits that don't
wait for the disk, room for 2,000 connections, and on Windows PostgreSQL's `lc_messages = 'C'`. DbPool's development command
`C-Set-TestDatabaseServerSettings [-Computer <machine>]` gives a machine's servers all of them. CI's servers keep
production's settings.

#### Using a service on another machine

A test project names the address of its service, the machine's name and the port the service listens at, in its build property
`CompzeDbPoolService`, and a `Directory.Build.props` names it for every project of a repository:

```xml
<CompzeDbPoolService>threadripper:7531</CompzeDbPoolService>
```

Without it, the tests look for a service on this machine at port 7531. `C-Set-TestDatabaseServers -Computer <machine>` points
the master connection strings above at that machine's servers, for a service started from DbPool's build to own;
`C-Set-TestDatabaseServers -ThisMachine` removes them.

### Test Databases

⚠️ **Important:** The service creates its databases on each server, named after its pool name: `compze_dbpool_000001` and
on. It keeps their reservations in memory: when it starts, it empties each database of its pool that it finds and lends it
again, even one a test still holds. Restart it when no tests run.

## Running Tests

### Performance Tuning

If tests are failing due to performance expectations on your machine, you can adjust the performance threshold using the `COMPOSABLE_MACHINE_SLOWNESS` environment variable.

#### COMPOSABLE_MACHINE_SLOWNESS

This environment variable lets you adjust the expectations for the performance tests.

**Example:** If you set it to `2.0`, performance tests are allowed to take 2.0 times as long to complete without failing.


### Test Configuration Options

Edit `TestUsingPluggableComponentCombinations` to control:
- Which persistence layers to test (MySQL by default, can enable SQL Server and PostgreSQL)
- Which dependency injection containers to test (Microsoft DI, Autofac)
- Other pluggable component combinations

## Common Issues

### Quick Start - Just Want to Code?
1. Clone the repository
2. Open the solution
3. Run tests
4. Start coding!

### Database Connection Failures

If tests fail with database connection errors
1. Verify your SQL server and the DbPool service are running
2. Check that the connection string is correct
3. Ensure you have appropriate permissions to create databases

### Performance Test Failures

If performance tests are failing:

1. Set `COMPOSABLE_MACHINE_SLOWNESS` to a higher value (e.g., `2.0` or `3.0`)
2. Close other resource-intensive applications
3. Check if background processes are affecting performance


## Contributing Documentation

The documentation website is in the `Website/` directory and uses DocFX.

See `Website/README.md` for instructions on building and running the documentation locally.

## Additional Resources

- [Main README](README.md)
- [Project Website](http://compze.net/)
