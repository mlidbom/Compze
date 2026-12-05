# Compze.Sql.Testing

What Compze's SQL testing packages share: `TestDatabaseSchemas`, which says who sets up the schemas of the test databases that a root
container's named domain databases reserve from a [DbPool](https://www.nuget.org/packages/Compze.DbPool).

Take the package of your database instead, which brings this one:
[Compze.Sql.PostgreSql.Testing](https://www.nuget.org/packages/Compze.Sql.PostgreSql.Testing),
[Compze.Sql.MySql.Testing](https://www.nuget.org/packages/Compze.Sql.MySql.Testing),
[Compze.Sql.MicrosoftSql.Testing](https://www.nuget.org/packages/Compze.Sql.MicrosoftSql.Testing) or
[Compze.Sql.Sqlite.Testing](https://www.nuget.org/packages/Compze.Sql.Sqlite.Testing).
