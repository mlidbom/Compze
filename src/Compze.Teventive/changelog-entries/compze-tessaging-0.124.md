- **Requires Compze.Tessaging.Abstractions 0.124.0-alpha (was 0.122.0-alpha).** Compze.Tessaging's
  [changelog](https://github.com/mlidbom/Compze.Tessaging/blob/main/src/Compze.Tessaging/CHANGELOG.md) describes what changed
  in endpoints. Three changes may need something from you:
  - **An endpoint that hands over to its successor cancels slow tueries.** These are the tueries from other endpoints and
    `TypermediaClient`s that are still running one second after its stop began. Their callers send them to the successor. Let
    each tuery handler that can run for more than a second observe its `CancellationToken`, or the stop waits for it, as before.
  - **`IEndpoint.StartAsync` always throws if the endpoint was told to stop before its start completed:** if it was stopped or
    disposed, the token passed to `StartAsync` was cancelled, or a fatal failure stopped it. Before, the start could succeed if
    the two happened at almost the same time. The exceptions are the same as before. If your code can stop an endpoint, or
    cancel that token, while the endpoint starts, check that it handles them.
  - **An exception and some log messages have new texts:** the `TimeoutException` of an endpoint's stop, the warning
    `Exception serving …`, and some messages at the levels information and debug. The last of these now have their exception as an
    exception, no longer in the text. If your code, your tests or a log monitor look for one of the texts, check it.
- **Raise all the packages released with Compze.Tessaging at once,** since each requires those of the others that it uses at
  exactly its own version.
