# An exactly-once endpoint runs work when asked to hand over

**Built, 2026-12-10,** on Magnus's go on topic `4dd5515c1a9444dea5c562c36e9e7602`, from the tooling's haigent that moves
the hub onto .NET's generic host. The public name, `WhenAskedToHandOver`, is that haigent's working name, marked
`review-naming:`.

**Asked to hand over, an endpoint declared with `HandsOverBetweenProcesses` now runs the work its declaration gives with
`WhenAskedToHandOver` first, while it still runs fully, then stops as before. The application stops there what it runs
through the endpoint outside its handlers, as `IEndpoint.StopAsync` tells it to do before a stop it calls itself.**

The gap it closes: the stop of a hand-over is Compze's, started from an ask that only Compze sees. The application learned
of it from `Stopped`, after the container was disposed. The hub's 16 loops that publish through its endpoint had their
publishes refused during the stop, and a loop between rounds went on to a disposed container.

## The public API

```csharp
public sealed class ExactlyOnceEndpointBuilder
{
   public ExactlyOnceEndpointBuilder WhenAskedToHandOver(Func<IRootResolver, CancellationToken, Task> work);
}
```

## The decisions

- **When it runs:** when the watch for an ask sees one, before the hand-over's stop begins, so before its first phase,
  and before the stop closes the endpoint to remote calls (`IWireOfTheEngine.OnStopRequested`). The watch runs it, on
  the thread pool and with no ambient transaction.
- **Only once the start has completed.** An ask during the start interrupts it at once, as before, and the start throws
  `EndpointHandedOverDuringItsStartException`: the application had no running endpoint to begin work through. The start's
  completion and the watch's choice take one monitor (`Endpoint.CompleteTheStartUnlessAHandOverHasBegun`,
  `Endpoint.HandOverAtOnceIfStillStarting`), so a start that completes just as an ask arrives throws too, rather than
  return as started while the endpoint hands itself over without the work. Before, such a start returned as started.
- **What the token means:** "no process asks for the endpoint any more, or a stop that began meanwhile is forced." While the
  work runs, the watch goes on looking every 500 ms (`EndpointProcessLock.OnceNoProcessAsksAsync`). The asking lock is held
  for exactly the asker's wait, and the asker can't take the endpoint while the work runs, so the token is cancelled once
  the asker has given up, crashed, or had its start cancelled: within the asking process's `waitingAtMost`, by
  construction, whatever the running process itself declared. A different wait in the new build, such as a longer one,
  needs nothing of the old. The rejected alternative, a token cancelled after the running process's own `waitingAtMost`,
  would have cut the work short when the asker waits longer, and run it on when the asker has gone.
- **Overrunning:** the endpoint waits for the work, however long it takes. Compze never stops an endpoint, nor disposes
  its container, under work that may still use it, as a stop never releases its lock under its own work. Once the work
  ends, the endpoint stops all the same: the ask was seen and the application's work may be half stopped, so it can't
  run on. The next process to claim it finds it free, as when an asker crashes after its ask was seen.
- **Throwing:** what the work throws doesn't stop the hand-over, and the stop that follows is today's. Several works run
  each whatever the ones before them threw, as teardown steps do. What they threw becomes one `AggregateException`
  saying the endpoint handed itself over all the same, which `Stopped` reports. It travels by the stop that awaits the
  watch, through `LocalTessagingEngine.Stopping.KeepWithoutForcing`: a failed phase forces its stop, which would have cut
  the hand-over's disposal to the five-second final join. Work that ends on its token without throwing reports nothing.
- **A stop the application begins while the work runs** waits for it in its phase "stopping its watch for another process
  asking for it, and waiting for any work it runs when asked to hand over to end", within its grace, and forcing it
  cancels the work's token, as it signals the endpoint's admitted calls and inbox tries. What the work threw, that stop
  reports. The work mustn't stop the endpoint itself: that stop would wait for the work. Refusing it, as a stop is
  refused in a unit of work that published through the endpoint, would need an async-local mark that work the hook
  starts and doesn't await would carry too, so it is documented instead.
- **Declared without `HandsOverBetweenProcesses`:** refused as the endpoint is built, since no process would ever ask.

## The cornerstone, walked through

Per-peer-pair exactly-once, in-order delivery, with the windows around marking a failure and the replacement topologies:

1. **During the work** the endpoint runs as it always has: its inbox handles, retries and marks failures, its outbox
   delivers, remote calls are admitted. What the work publishes or sends goes through the same units of work as any
   application code running beside a running endpoint, which was always possible. Nothing new is delivered differently.
2. **The process lock** is held throughout. The asker waits on the asking lock, as before. One process runs the endpoint.
3. **The stop that follows** is the stop of 0.43, unchanged: its walk-through in
   [the hand-over's record](an-exactly-once-endpoint-hands-over-between-processes.md) holds as it stands. A failed work
   doesn't force it.
4. **A replacement that gives up during the work**, or crashes, leaves the endpoint to stop and hand over to no one, as the
   crash table there already says for an asker that dies after its ask was seen. Unhandled tessages stay in the inbox for
   the next start, in their order.
5. **The start that now throws** where it returned stops through the same hand-over stop as before.

**No guarantee is weakened.** What changes is availability only: the asker waits as long as the work takes, and the work's
time counts against its `waitingAtMost`.

## The specifications

In `Compze.Tests.Integration.Tessaging.EndpointHandOver`, `[PCT]`, the `VocabKeeper` endpoint declaring the work whenever
it hands over:

- **The work runs first, on a running endpoint:** it changes the vocab's meaning in a unit of work, which publishes through
  the endpoint, sends itself an append, which the first's inbox tries, and is held: meanwhile the first still runs and
  hasn't stopped, and the second hasn't claimed the endpoint. The second's first load reads the meaning with the number
  appended.
- **Work that throws:** the second runs, and the first's `Stopped` faults with one failure that holds only what the work
  threw, though its container's disposal is held six seconds, past the final join a forced stop would have given it.
- **An asker that gives up:** the work's token is cancelled no sooner than the two seconds the asker waits, the first
  stops without failure, and a third instance claims the endpoint.
- **A stop during the work:** it hasn't ended a second in, nor cancelled the token; forcing it cancels the token.
- **An ask during the start:** the interrupted instance never runs its work.
- **Declaring it without the hand-over** is refused.
