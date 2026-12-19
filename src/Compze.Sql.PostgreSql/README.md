# Compze.Sql.PostgreSql

Declares the PostgreSQL domain database that a container's Compze components store their data in: the tevent store, the
memory image state store, the document db, and Tessaging's inbox and outbox. Each component's PostgreSQL package adds its
tables to it.

```csharp
using Compze.Sql.PostgreSql.Wiring;

registrar.PgSqlDomainDatabase("Accounts");                   // ConnectionStrings:Accounts, from the container's IConfiguration
registrar.PgSqlDomainDatabase("Accounts", connectionString); // or the connection string itself
```

Test databases from a DbPool, for the same declarations, come with Compze.Sql.PostgreSql.Testing. The plumbing the components
share is Compze.Internals.Sql.PostgreSql, for implementing storage for Compze components.
