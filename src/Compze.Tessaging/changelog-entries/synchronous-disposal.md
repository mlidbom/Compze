- **Breaking.** Once a plain container has created its local Tessaging engine, synchronous disposal throws
  `System.InvalidOperationException` until the engine has stopped. Nothing is disposed. Await
  `ILocalTessagingEngine.StopAsync` first to dispose synchronous components on the calling thread, or use
  `await using` to let `IAsyncDisposable.DisposeAsync` stop the engine and drain observers before disposal.
- Asynchronous inbox operations now await disposal of their scopes. Replacing a peer connection awaits the old
  sender before starting the replacement, without holding the router's lock.
- A failed endpoint build rethrows the original exception. Cleanup of the partial container can finish in the
  background. Its task is available in writable `Exception.Data` under `Compze.Tessaging.EndpointBuilder.DisposeAfterFailedBuildAsync`.
