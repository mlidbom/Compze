- **Requires the Compze.Internals.Sql packages at 0.82.0-alpha, with Compze.Internals.Serialization 0.80.0-alpha and
  Compze.SerializedData 0.2.0-alpha, breaking releases of theirs.** Raise them together with Compze: an earlier build of
  one fails at run time against the others, in a migration, and NuGet doesn't warn of it.
  A serialized data migration's `From` and `To` are `SourceVersions` and `TargetVersions`, on `ISerializedDataMigration`
  and `SerializedDataMigrationResult`, and the parameter `keyOf` of `ISerializedDataMigration.RewriteInBatchesAsync` is
  `keySelector`. In a test's registration, `TestDatabaseSchemas.SetUpByThePool` and `CreatedByTheirUsers` are
  `CreatedByPool` and `CreatedByUsers`. The schema and what is stored are unchanged.
  See the [Compze.Internals.Sql.SerializedData changelog](https://github.com/mlidbom/Compze.Infrastructure/blob/Compze.Internals.Sql.SerializedData/v0.82.0-alpha/src/Compze.Internals.Sql.SerializedData/CHANGELOG.md#0820-alpha).
