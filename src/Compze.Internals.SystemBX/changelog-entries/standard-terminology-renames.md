- **Renamed for standard terms, with no change in behavior.** Replace each sname on the left with the one on the right:
  - `IFailuresReportedOncePerRun` → `IDeduplicatingFailureReporter`
  - `IFailuresReportedOncePerRunForEach<TThing>` → `IDeduplicatingFailureReporter<TKey>`
  - `ARoundSucceeded()` on both → `ReportSuccess()`, and `Forget(thing)` → `Reset(key)`
  - the parameters `reportAFailure` and `reportTheRecovery` of both `New` factories → `onFailure` and `onRecovery`
  - `ProcessIdentity.OfCurrentProcess` → `ProcessIdentity.Current`
  - `IAsyncLock.SetTimeToWaitForStackTrace(timeToWaitForStackTrace)` → `SetStackTraceFetchTimeout(timeout)`
  - `CollectionsBX.GenericBX.ReadonlyCollectionsBX` → `ReadOnlyCollectionsBX`
  - the parameter `theString` of `StringBX.Pluralize` → `singular`
- **The factory of `IDeduplicatingFailureReporter<TKey>` moved:** `IFailuresReportedOncePerRunForEach.New<TThing>(…)`
  is now `IDeduplicatingFailureReporter.New<TKey>(…)`, beside the factory of the reporter without keys. The interface
  that held only that factory is gone.
- **Removed `EnumerableBX.ChopIntoSizesOf(size)`.** Use .NET's `Enumerable.Chunk(size)`, which splits a sequence into
  arrays of that size in the same way.
