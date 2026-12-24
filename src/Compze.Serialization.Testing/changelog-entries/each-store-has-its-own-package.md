- **Each store's samples are now in a testing package of their own, and a specification declares its stores.** This package knows no
  store any more, so it brings none along. The samples already stored still read back: their files haven't changed. To upgrade:
  - **Reference the testing package of each store you use,** and add a `using` for its namespace, which is the package's name:
    Compze.Teventive.MemoryImageStateStore.Testing for `Snapshot`, Compze.Teventive.TeventStore.Testing for `Tevent`,
    Compze.Tessaging.Testing for `Tessage`, and Compze.DocumentDb.Testing for `Document`.
  - **Declare the stores where you create the samples,** in the new argument of `ISerializationSamples.FromFolder`:
    `stores => stores.MemoryImageStateStore().Tessaging()`.
  - **List a value for every declared store that persists a class.** An exactly-once tevent that a tevent store persists too is
    listed with both `Tevent` and `Tessage`. Listing it once was enough before, and left the other store's form of it unguarded.
  - **If you have samples of a store you don't have,** such as tevents without a tevent store, delete them and their listings. A stored
    sample of a store that isn't declared fails the check.
- **A store of your own can have samples too:** implement `ISampledStore` for it.
- **A snapshot known by its class's type id reads back even when none is listed by it,** since the store tells its snapshot type from
  the class.
