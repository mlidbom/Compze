- Use `IAsyncDisposable.DisposeAsync` on the memory image state store's container. It awaits release of the tables'
  database process lock. Synchronous container disposal now throws before disposal.
