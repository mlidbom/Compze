- **Renamed for the spelling `ReadOnly`, as in .NET's `IReadOnlyList`, with no change in behavior:** the tuery
  `TeventStoreApi.TueryApi.GetReadonlyCopyOfTaggregateVersion<TTaggregate>` →
  `GetReadOnlyCopyOfTaggregateVersion<TTaggregate>`. It is a strictly local tuery, never stored or sent.
