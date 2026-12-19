- **Breaking.** `IConfigurationParameterProvider` is gone. The SQL domain database declarations by a connection string's
  name, such as `PgSqlDomainDatabase("Accounts")`, read .NET's `IConfiguration` instead.
