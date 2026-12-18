- **Breaking.** `AutofacContainer.Dispose` and synchronous disposal of its scopes now throw
  `System.InvalidOperationException` before disposal if a Compze component they own requires asynchronous disposal.
  Use `await using` or `IAsyncDisposable.DisposeAsync`.
