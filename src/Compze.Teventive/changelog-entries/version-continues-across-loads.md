- **`ITaggregate.Version` means the same in every store.** A memory image state store now persists it, so it continues across
  loads, as it always did in a tevent store. Until now, each load restored a taggregate at version 1, and two of its tevents
  could have the same `ITaggregateTevent.TaggregateVersion`.
