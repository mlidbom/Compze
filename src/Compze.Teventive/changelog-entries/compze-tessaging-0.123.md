- **Requires Compze.Tessaging.Abstractions 0.123.0-alpha (was 0.122.0-alpha).** Compze.Tessaging's
  [changelog](https://github.com/mlidbom/Compze.Tessaging/blob/main/src/Compze.Tessaging/CHANGELOG.md) describes what changed
  in endpoints. Two changes may need something from you:
  - **An endpoint that hands over to its successor cancels slow tueries.** These are the tueries from other endpoints and
    `TypermediaClient`s that are still running one second after its stop began. Their callers send them to the successor. Let
    each tuery handler that can run for more than a second observe its `CancellationToken`, or the stop waits for it, as before.
  - **Two messages have new texts:** the `TimeoutException` of an endpoint's stop, and the warning `Exception serving …`. If
    your code, your tests or a log monitor look for one, check it.
- **Raise all the packages released with Compze.Tessaging at once,** since each requires those of the others that it uses at
  exactly its own version.
