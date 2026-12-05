> **Discontinued:** this is the last version of Compze.Teventive.MemoryImageStateStore.Sqlite. Compze no longer supports SQLite: it runs one writer at a time, so it could never be a fully supported persistence layer. Use Compze.Teventive.MemoryImageStateStore.MicrosoftSql for SQL Server, Compze.Teventive.MemoryImageStateStore.PostgreSql for PostgreSQL or Compze.Teventive.MemoryImageStateStore.MySql for MySQL.

# Compze.Teventive.MemoryImageStateStore.Sqlite

The SQLite tables of [Compze](https://github.com/mlidbom/Compze)'s memory image state store: for a store kept in a SQLite domain database's tables, which one memory image at a time uses, holding a process lock of the database while it does.

## What is Compze?

Compze is a .NET framework for building expressive domains through **Teventive programming** and **Typermedia APIs**. [Learn more](https://compze.net/)

## Installation

```shell
dotnet add package Compze.Teventive.MemoryImageStateStore.Sqlite
```

## What's in this package?

- **`SqliteMemoryImageStateStoreSqlLayer()`** — declared beside the domain database, `registrar.SqliteDomainDatabase(connectionStringName).SqliteMemoryImageStateStoreSqlLayer()`, it contributes the store's tables to the database's schema and registers their SQL, for a store composed with `StoredInTheDomainDatabase(...)`.

## Related packages

| Package | Description |
|---------|-------------|
| [Compze.Teventive.MemoryImageStateStore](https://www.nuget.org/packages/Compze.Teventive.MemoryImageStateStore) | The memory image state store |

## License

Apache-2.0
