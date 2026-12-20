- **Requires Compze.Internals.Serialization at 0.80.0-alpha and Compze.SerializedData at 0.2.0-alpha, breaking releases
  of theirs.** Raise them together with Compze and the Compze.Internals.Sql packages at 0.82.0-alpha.
  Code that reads stored JSON directly renames its calls: `IStoredJson.DescribeLosses`, `IStoredJson.GetStoredMembers` and
  `IStoredJson.For`, the named argument `isNoneType`, `StoredMember.HasValue` and `StoredMember.FullName`,
  `SerializedDataVersions.GetVersion`, and `SourceVersions` and `TargetVersions` on `SerializedDataMigrationResult`.
  The stored JSON's format is unchanged.
  See the [Compze.Internals.Serialization changelog](https://github.com/mlidbom/Compze.Infrastructure/blob/Compze.Internals.Serialization/v0.80.0-alpha/src/Compze.Internals.Serialization/CHANGELOG.md#0800-alpha).
