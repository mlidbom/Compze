# Compze.DbPool.PostgreSql

Empty PostgreSQL databases on demand for integration testing etc.

PostgreSQL support for [Compze.DbPool](https://www.nuget.org/packages/Compze.DbPool).

## Named domain databases in tests

`PgSqlTestDatabases()` on the root registrar supplies pooled databases to named domain database declarations. Select the pool before declaring a named domain database. A late selection fails during registration. Pass a reservation length or use the pool's default. Clones reuse the root's reservations.
