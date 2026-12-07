# Compze.Teventive.MemoryImageStateStore.MicrosoftSql

The SQL Server tables of [Compze](https://github.com/mlidbom/Compze)'s memory image state store: for a store kept in a SQL Server domain database's tables, which one memory image at a time uses, holding a process lock of the database while it does.

## What is Compze?

Compze is a .NET framework for building expressive domains through **Teventive programming** and **Typermedia APIs**. [Learn more](https://compze.net/)

## Installation

```shell
dotnet add package Compze.Teventive.MemoryImageStateStore.MicrosoftSql
```

## What's in this package?

- **`MsSqlMemoryImageStateStoreSqlLayer()`** — declared beside the domain database, `registrar.MsSqlDomainDatabase(connectionStringName).MsSqlMemoryImageStateStoreSqlLayer()`, it contributes the store's tables to the database's schema and registers their SQL, for a store composed with `StoredInTheDomainDatabase(...)`.
- **Each row holds the hash of its snapshot,** a column the database computes as it writes the row. A store's start reads only each row's id and hash, and the snapshots of the rows its cache doesn't hold with that hash, when it starts from a cache such as Compze.Teventive.MemoryImageStateStore.MemoryPack's. Tables created by an earlier version get the column at the first start, which computes the hash of every row.

## Related packages

| Package | Description |
|---------|-------------|
| [Compze.Teventive.MemoryImageStateStore](https://www.nuget.org/packages/Compze.Teventive.MemoryImageStateStore) | The memory image state store |

## License

Apache-2.0
