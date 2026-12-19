# Compze.Sql.MicrosoftSql

Declares the SQL Server domain database that a container's Compze components store their data in: the tevent store, the
memory image state store, the document db, and Tessaging's inbox and outbox. Each component's SQL Server package adds its
tables to it.

```csharp
using Compze.Sql.MicrosoftSql.Wiring;

registrar.MsSqlDomainDatabase("Accounts");                   // ConnectionStrings:Accounts, from the container's IConfiguration
registrar.MsSqlDomainDatabase("Accounts", connectionString); // or the connection string itself
```

Test databases from a DbPool, for the same declarations, come with Compze.Sql.MicrosoftSql.Testing. The plumbing the components
share is Compze.Internals.Sql.MicrosoftSql, for implementing storage for Compze components.
