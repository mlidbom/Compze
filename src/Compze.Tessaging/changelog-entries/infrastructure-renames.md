- **Requires Compze.Internals.Serialization at 0.80.0-alpha and Compze.SerializedData at 0.2.0-alpha, breaking releases
  of theirs.** Raise them together with Compze and the Compze.Internals.Sql packages at 0.82.0-alpha.
  Code that reads stored JSON directly renames its calls: `IStoredJson.DescribeLosses`, `IStoredJson.GetStoredMembers` and
  `IStoredJson.For`, the named argument `isNoneType`, `StoredMember.HasValue` and `StoredMember.FullName`,
  `SerializedDataVersions.GetVersion`, and `SourceVersions` and `TargetVersions` on `SerializedDataMigrationResult`.
  The stored JSON's format is unchanged.
  See the [Compze.Internals.Serialization changelog](https://github.com/mlidbom/Compze.Infrastructure/blob/Compze.Internals.Serialization/v0.80.0-alpha/src/Compze.Internals.Serialization/CHANGELOG.md#0800-alpha).
- **Requires Compze.UnitOfWork and Compze.Internals.UnitOfWork at 0.80.0-alpha.** The public API of Compze.UnitOfWork is
  unchanged. Code that calls the participation extensions of Compze.Internals.UnitOfWork renames its calls:
  `IUnitOfWorkResolver.JoinAmbientTransaction`, `IUnitOfWorkResolver.FindManaging`, `UnitOfWorkId.Current`, which is a
  property now, and `UnitOfWorkId.TryReportPostCommitFailure`.
  See the [Compze.Internals.UnitOfWork changelog](https://github.com/mlidbom/Compze.Infrastructure/blob/Compze.Internals.UnitOfWork/v0.80.0-alpha/src/Compze.Internals.UnitOfWork/CHANGELOG.md#0800-alpha).
