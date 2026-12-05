# Changelog

All notable changes to Compze.Sql.Sqlite.Testing will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/).

## 0.1.0-alpha

- **`SqliteTestDatabases()` and `SqliteMemoryTestDatabases()` moved here from Compze.DbPool.Sqlite,** unchanged but for their namespace, now `Compze.Sql.Sqlite.Testing`: a root container's named domain databases, and those of its clones, use SQLite test databases from a DbPool, in files or in memory.
