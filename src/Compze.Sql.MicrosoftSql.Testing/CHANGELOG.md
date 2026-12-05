# Changelog

All notable changes to Compze.Sql.MicrosoftSql.Testing will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/).

## 0.1.0-alpha

- **`MsSqlTestDatabases()` moved here from Compze.DbPool.MicrosoftSql,** unchanged but for its namespace, now `Compze.Sql.MicrosoftSql.Testing`: a root container's named domain databases, and those of its clones, use test databases from a DbPool, by default with the schemas the containers that use them declare. Its pool closes the idle connections of the pools Compze keeps on each database before it gives the database back, as before.
