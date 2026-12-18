- **Breaking.** `MicrosoftContainer.Dispose` and synchronous disposal of its scopes now call
  `IDisposable.Dispose` on the caller's thread. An owned async-only Compze component causes
  `System.InvalidOperationException` before disposal. Use `await using` or `IAsyncDisposable.DisposeAsync`.
