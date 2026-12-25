- **`UseMemoryPackCache` is called where the classes are declared,** since Compze.Teventive.MemoryImageStateStore's
  `StoreInDomainDatabase` and `StoreInJsonFiles` now declare them:
  `store.StoreInDomainDatabase(database => database.UseMemoryPackCache(cacheFolder).Taggregate(dependencies => new Vocab(dependencies)))`.
  This package's own API and the caches it has written are unchanged. A store that uses both storages can have a cache for each.
