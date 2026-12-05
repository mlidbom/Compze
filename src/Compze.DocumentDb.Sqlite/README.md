> **Discontinued:** this is the last version of Compze.DocumentDb.Sqlite. Compze no longer supports SQLite: it runs one writer at a time, so it could never be a fully supported persistence layer. Use Compze.DocumentDb.MicrosoftSql for SQL Server, Compze.DocumentDb.PostgreSql for PostgreSQL or Compze.DocumentDb.MySql for MySQL.

# Compze.DocumentDb.Sqlite

SQLite backend for [Compze.DocumentDb](https://www.nuget.org/packages/Compze.DocumentDb) — a SQLite `IDocumentDbSqlLayer` implementation providing typed document storage on SQLite.

## What is Compze?

Compze is a .NET framework for building expressive domains through **Teventive programming** and **Typermedia APIs**. [Learn more](https://compze.net/)

## Installation

```shell
dotnet add package Compze.DocumentDb.Sqlite
```

## License

Apache-2.0
