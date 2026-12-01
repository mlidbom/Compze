# Compze.DbPool.Sqlite

Empty SQLite databases on demand for integration testing etc.

SQLite support for [Compze.DbPool](https://www.nuget.org/packages/Compze.DbPool).

## Named domain databases in tests

`SqliteTestDatabases()` and `SqliteMemoryTestDatabases()` on the root registrar supplies pooled databases to named domain database declarations. Select the pool before declaring a named domain database. A late selection fails during registration. Pass a reservation length or use the pool's default. Clones reuse the root's reservations.
