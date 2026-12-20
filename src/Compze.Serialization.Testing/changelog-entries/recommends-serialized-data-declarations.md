- **A sample that doesn't read back recommends Compze.SerializedData's declarations,** in the check's message and in the
  README: `[RenamedFrom("…", version: n)]` on a renamed member and `[RemovedMember("…", version: n)]` on a type a member
  was removed from, with the assembly's `SerializedDataVersion` raised to n and the domain database migrated as the build
  is deployed. It recommended `[JsonPropertyName]` and `[RemovedMembers]`, which still work. compze.net's
  [Serialized data versions](https://compze.net/docs/serialized-data/serialized-data-versions.html) says more.
