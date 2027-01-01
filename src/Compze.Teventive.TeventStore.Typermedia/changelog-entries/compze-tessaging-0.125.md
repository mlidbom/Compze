- **Upgrade all of an application's processes together.** Compze.Tessaging 0.125.0-alpha changes what the processes send each
  other, so a process that has it can't call one that has an earlier version, nor be called by it. Such a call fails, usually
  after 30 seconds, when the handler-availability timeout expires. Exactly-once tessages wait in the outbox until both
  processes are upgraded. What is stored is unchanged, and so is Compze.Tessaging's public API.
- **Requires Compze.Tessaging 0.125.0-alpha (was 0.122.0-alpha).** Compze.Tessaging's
  [changelog](https://github.com/mlidbom/Compze.Tessaging/blob/main/src/Compze.Tessaging/CHANGELOG.md) describes what changed
  in endpoints. Four more changes may need something from you:
  - **An endpoint that hands over to its successor cancels slow tueries.** These are the tueries from other endpoints and
    `TypermediaClient`s that are still running one second after its stop began. Their callers send them to the successor. Let
    each tuery handler that can run for more than a second observe its `CancellationToken`, or the stop waits for it, as before.
  - **`IEndpoint.StartAsync` always throws if the endpoint was told to stop before its start completed:** if it was stopped or
    disposed, the token passed to `StartAsync` was cancelled, or a fatal failure stopped it. Before, the start could succeed if
    the two happened at almost the same time. If your code can stop an endpoint, or cancel that token, while the endpoint
    starts, check that it handles the exception.
  - **`IEndpoint.StartAsync` throws an `OperationCanceledException`, without waiting for the stop, also if the endpoint was
    stopped or disposed right after the call.** Before, it threw in this case only when the endpoint had stopped, and the
    exception was an `InvalidOperationException` or an `ObjectDisposedException`. If your code catches one of these for this
    case, catch the `OperationCanceledException` instead. If it then needs the endpoint to have stopped, await
    `IEndpoint.Stopped`.
  - **An exception and some log messages have new texts:** the `TimeoutException` of an endpoint's stop, the warning
    `Exception serving …`, and some messages at the levels information and debug. The last of these now have their exception as an
    exception, no longer in the text. If your code, your tests or a log monitor look for one of the texts, check it.
- **Fixed, if you use the TCP transport: a tessage could go to the wrong endpoint.** This could happen when an endpoint had
  stopped listening and another endpoint had got its port. An exactly-once tessage could be lost. Now the sender verifies which
  endpoint it has reached before it sends anything.
- **Requires Compze.Internals.Logging 0.82.0-alpha (was 0.79.0-alpha), through Compze.Tessaging and
  Compze.Teventive.TeventStore.** If you reference it yourself, raise it too. Code that only calls `ILogger` and
  `IActivityScope` needs no change. If you implement one of them yourself, add its new members. The text of the log line of a
  failed activity has changed, and an activity started at `LogLevel.Error` now logs its lines at that level.
  Compze.Internals.Logging's
  [changelog](https://github.com/mlidbom/Compze.Infrastructure/blob/main/src/Compze.Internals.Logging/CHANGELOG.md) has the
  details.
- **Raise all the packages released with Compze.Tessaging at once,** since each requires those of the others that it uses at
  exactly its own version.
