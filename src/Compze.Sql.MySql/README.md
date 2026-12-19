# Compze.Sql.MySql

Declares the MySQL domain database that a container's Compze components store their data in: the tevent store, the
memory image state store, the document db, and Tessaging's inbox and outbox. Each component's MySQL package adds its
tables to it.

```csharp
using Compze.Sql.MySql.Wiring;

registrar.MySqlDomainDatabase("Accounts");                   // ConnectionStrings:Accounts, from the container's IConfiguration
registrar.MySqlDomainDatabase("Accounts", connectionString); // or the connection string itself
```

Test databases from a DbPool, for the same declarations, come with Compze.Sql.MySql.Testing. The plumbing the components
share is Compze.Internals.Sql.MySql, for implementing storage for Compze components.
