- **Breaking: renamed to Compze.Serialization.Testing, from Compze.Serialization.SystemTextJson.Testing,** whose last
  release is 0.75.0-alpha, since Compze.Serialization.SystemTextJson is no more. Its namespace is
  `Compze.Serialization.Testing`: change your `using Compze.Serialization.SystemTextJson.Testing;`. Its API is as it was.
- **It writes each kind of value with the serializer of the store that keeps it,** and so depends on Compze.Tessaging,
  Compze.Teventive.TeventStore, Compze.Teventive.MemoryImageStateStore and Compze.DocumentDb.
