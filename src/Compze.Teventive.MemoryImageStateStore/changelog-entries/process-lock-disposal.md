- **Breaking.** Dispose a container that has created a memory image state store with `await using` or
  `IAsyncDisposable.DisposeAsync`, including for files and in-memory stores. Synchronous disposal throws before
  releasing anything. Disposal awaits outstanding loads and prepared writes before releasing the storage lock.
