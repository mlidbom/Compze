- **Breaking change for compiled consumers: `TeventStoreExtensions` is `TeventStoreMI`.** Rebuild against this version.
  Code that calls `StreamTaggregateIdsInCreationOrder<TTaggregateTevent>()` as a member needs no change.
