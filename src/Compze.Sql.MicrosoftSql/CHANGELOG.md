# Changelog

All notable changes to Compze.Sql.MicrosoftSql will be documented in this file. Its changes up to 0.72.0-alpha, when it also held
what is Compze.Internals.Sql.MicrosoftSql now, are in Compze.Internals.Sql.MicrosoftSql's changelog.

The format is based on [Keep a Changelog](https://keepachangelog.com/).

## 0.75.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.74.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.73.0-alpha

- **Breaking.** `MsSqlDomainDatabase(connectionStringName)` reads its connection string from .NET's `IConfiguration`, which the
  container resolves: `ConnectionStrings:<connectionStringName>`. `IConfigurationParameterProvider` is gone: register the
  application's `IConfiguration` in the container instead.
- **Breaking: the package holds only the domain database declarations,** `MsSqlDomainDatabase(...)`, in
  `Compze.Sql.MicrosoftSql.Wiring` as before. What Compze's SQL Server backends share, the connection pool and connections, commands,
  schema and process locks, is Compze.Internals.Sql.MicrosoftSql, which this package references.
