> **Discontinued:** this is the last version of Compze.TypeIdentifiers.Interning.Sqlite. Compze no longer supports SQLite: it runs one writer at a time, so it could never be a fully supported persistence layer. Use Compze.TypeIdentifiers.Interning.MicrosoftSql for SQL Server, Compze.TypeIdentifiers.Interning.PostgreSql for PostgreSQL or Compze.TypeIdentifiers.Interning.MySql for MySQL.

# Compze.TypeIdentifiers.Interning.Sqlite

SQLite backend for [Compze.TypeIdentifiers.Interning](https://www.nuget.org/packages/Compze.TypeIdentifiers.Interning) — a SQLite `ITypeIdInternerPersistence` implementation that stores the database-local `TypeId` → `int` mapping in SQLite.

## What is Compze?

Compze is a .NET framework for building expressive domains through **Teventive programming** and **Typermedia APIs**. [Learn more](https://compze.net/)

## Installation

```shell
dotnet add package Compze.TypeIdentifiers.Interning.Sqlite
```

## License

Apache-2.0
