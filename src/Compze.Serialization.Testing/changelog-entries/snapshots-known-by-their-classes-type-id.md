- **`Snapshot<TTaggregate, TSnapshot>(snapshot)`, with no name, lists a snapshot among its class's samples known by the
  class's TypeId,** so renaming the class, or the words of its domain, changes no sample. The class needs a mapping in
  an assembly declared to the samples, `types => types.MapTypesFromAssemblyContaining<VocabNote>()`; listing the
  snapshot of a class with none throws, naming it. The sample's file is named by the class's name.
  `Snapshot<TTaggregate, TSnapshot>("vocab", snapshot)` keeps knowing them by the name you give.
