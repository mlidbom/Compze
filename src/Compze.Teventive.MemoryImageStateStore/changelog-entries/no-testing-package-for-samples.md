- **The package Compze.Teventive.MemoryImageStateStore.Testing is gone:** Compze.Serialization.Testing replaces it. It lists a snapshot with `Sample(snapshot, storedAs: typeof(TheTaggregate))`. Its last release is 0.115.0-alpha. The
  [changelog of Compze.Serialization.Testing](https://github.com/mlidbom/Compze.Infrastructure/blob/main/src/Compze.Serialization.Testing/CHANGELOG.md)
  says how to upgrade. The samples you have stored still read back.
- **Requires Compze.Internals.Serialization 0.116.0-alpha (was 0.81.0-alpha).** Raise the two together where you pin both: a mix fails.
