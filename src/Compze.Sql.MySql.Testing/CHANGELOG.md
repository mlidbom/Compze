# Changelog

All notable changes to Compze.Sql.MySql.Testing will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/).

## 0.1.0-alpha

- **`MySqlTestDatabases()` moved here from Compze.DbPool.MySql,** unchanged but for its namespace, now `Compze.Sql.MySql.Testing`: a root container's named domain databases, and those of its clones, use test databases from a DbPool, by default with the schemas the containers that use them declare. Its pool closes the idle connections of the pools Compze keeps on each database before it gives the database back, as before.
