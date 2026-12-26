- **The documentation of `ITaggregateClassesBuilder.Taggregate(registration)` no longer advises against reading other
  taggregates.** It says how: the taggregate takes the `ITaggregateStoreReader` in its constructor and holds an
  `ITaggregateReference` to the other taggregate, not an instance.
