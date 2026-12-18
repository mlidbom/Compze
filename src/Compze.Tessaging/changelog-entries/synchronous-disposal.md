- **Breaking.** Once a plain container has created its local Tessaging engine, synchronous disposal throws
  `System.InvalidOperationException` until the engine has stopped. Nothing is disposed. Await
  `ILocalTessagingEngine.StopAsync` first to dispose synchronous components on the calling thread, or use
  `await using` to let `IAsyncDisposable.DisposeAsync` stop the engine and drain observers before disposal.
- Asynchronous inbox operations now await disposal of their scopes.
