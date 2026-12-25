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

By default, tests reserve databases from the **DbPool service on the machine running the tests**, at `127.0.0.1:7531`.
The service owns the SQL servers in its configuration file and lends databases to test processes.

#### Running a service on this machine

Install the service and configure its SQL servers using the [Compze.DbPool.Service package instructions](https://www.nuget.org/packages/Compze.DbPool.Service).
Run `compze-dbpool-service status` to see which servers it owns and which databases it has lent.

The service's package instructions describe the test server settings: room for 2,000 connections and PostgreSQL's
`lc_messages = 'C'` on Windows. Each server keeps the commit settings it is installed with, whose commits wait for the disk,
as production's do: it may hold more than test databases. The tests still commit without waiting: a pool asks for
`CommitDurability.Fastest` unless told otherwise, which the service gives on PostgreSQL and SQL Server for each session or
database, and on MySQL from a second MySQL server set up for speed, which the package instructions tell how to install.
A performance test that asserts its timings asks for `Full`. CI's servers keep production settings.

#### Using a service on another machine

Set the `CompzeDbPoolService` environment variable in the shell that builds the tests. This example uses a service
on a machine called `db-host`, after loading the development commands.

```powershell
$env:CompzeDbPoolService = 'db-host:7531'
C-Build
```

The build writes the address into the test program's `*.runtimeconfig.json`. To use the local service again, clear
the variable in that shell with `Remove-Item Env:CompzeDbPoolService` and run `C-Build` again.

### Test Databases

⚠️ **Important:** The service creates its databases on each server, named after its pool name: `compze_dbpool_000001` and
on. It keeps their reservations in memory: when it starts, it empties each database of its pool that it finds and lends it
again, even one a test still holds. Restart it when no tests run.

## Running Tests

### Performance Tuning

If tests are failing due to performance expectations on your machine, you can adjust the performance threshold using the `COMPZE_MACHINE_SLOWNESS` environment variable.

#### COMPZE_MACHINE_SLOWNESS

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

1. Set `COMPZE_MACHINE_SLOWNESS` to a higher value (e.g., `2.0` or `3.0`)
2. Close other resource-intensive applications
3. Check if background processes are affecting performance


## Contributing Documentation

Compze's pages on [compze.net](https://compze.net/) are in the `_docs/` folders, beside the code they document:
[Documentation-CoLocation.README.md](src/Documentation-CoLocation.README.md) describes how. `C-Build-Website -Serve` builds the site
with your changes, and shows it.

The rest of the site, such as its front page, Concepts and the navigation, is in
[Compze.Website](https://github.com/mlidbom/Compze.Website), and the pages on Tessaging and Typermedia are in
[Compze.Tessaging](https://github.com/mlidbom/Compze.Tessaging).

## Additional Resources

- [Main README](README.md)
- [Project Website](http://compze.net/)
