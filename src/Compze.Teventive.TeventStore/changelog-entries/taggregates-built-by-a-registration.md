- **A taggregate class can take services of the container in its constructor,** as many as it needs, as in the memory image
  state store. Declare it with a registration: `store.Taggregate(TrackedTransient.For<Invoice>().CreatedBy((TaggregateDependencies
  dependencies, TaxRates taxRates) => new Invoice(dependencies, taxRates)))`. The services must be singletons, the
  registration a `TrackedTransient`, and the class not `IDisposable` or `IAsyncDisposable`. A class declared with a factory
  works as before, and what is stored is unchanged.
- **A taggregate can thereby read other taggregates,** by taking the `ITaggregateStoreReader` and holding an
  `ITaggregateReference`. [A taggregate that reads another](https://compze.net/Compze/Teventive/Taggregates/_docs/the-tevent-store.html#a-taggregate-that-reads-another)
  says what that means in the tevent store, which builds a taggregate from its history each time it is read.
