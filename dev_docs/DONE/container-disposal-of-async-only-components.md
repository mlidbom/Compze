# Containers: a synchronous Dispose throws on components that are only async-disposable

Decided on 2026-11-14 and completed on 2026-12-18, including the stop of an engine in a plain container.
[Synchronous Dispose that waits for asynchronous teardown: do the 2026-11-14 decision now](cloyt:topic?id=8b02c60da62a484099be31acc26b5128)

## What shipped

Each Compze container and scope remembers the first actual component it created that implements only
`System.IAsyncDisposable`. `DisposalRequirements.AssertCanDisposeSynchronously` checks this before disposal starts.
A rejected call leaves every component available for `IAsyncDisposable.DisposeAsync`. External instances, including
singletons borrowed from a parent, remain the owner's responsibility. Native registrations made outside Compze's
registrar follow the underlying provider's rules.

- Microsoft DI 11 already disposes a shared factory result once. Its factory's provider identifies who owns the
  result, even for a singleton requested by a scope. Microsoft DI still owns the disposal list.
- Autofac still interleaves Compze releases with native ones. The lifetime scope that owns a release records the
  requirement. Neither adapter takes a second ownership of the instance.
- Asynchronous units of work and isolated scopes await disposal. Use those forms when the scope can own async-only
  components. A synchronous unit of work checks before commit so a refusal rolls back. The
  scope then refuses any new async-only component at resolution. A component that only the result of a factory
  revealed as async-only is disposed before its dependencies. The root awaits outstanding cleanup when disposed
  asynchronously. Either disposal path reports failures, and completed successes are forgotten.
- A plain container that created its Tessaging engine requires its stop to have finished, even when idle.
  Await `ILocalTessagingEngine.StopAsync` first for caller-thread disposal, or await container disposal to stop
  and drain. A fatal timeout can precede actual completion, so the check uses `LocalTessagingEngine.StoppingFinished`.
- Once created, a memory image state store requires asynchronous disposal. `StorageLock.DisposeAsync` closes
  admission before waiting for outstanding uses and releases the hold only after they end. The SQL hold cancels
  and awaits its keepalive loop before releasing the database session.

## Replacing a connection

The single reconciliation pass removes the old route and detaches the best-effort queue under the router's monitor.
It then awaits the old streams outside that monitor before installing a successor. Until the new route exists, the
peer is disconnected. A peer declared with `EndpointBuilder.DoNotQueueTeventsFor` declines publications during
that interval. A rediscovery selected earlier in the pass cannot remove a newer connection.

For exactly-once delivery the durable outbox still binds each row to one receiver. The old writer has ended and
unregistered before its successor registers for numbering and loads the backlog. A row numbered in between is in
the backlog. A concurrent offer of the same sequence merges with the backlog entry. If the sender crashed or
failed to mark an acknowledged row, the same receiver deduplicates its retry before accepting the next sequence.
A replacement handler on another endpoint cannot inherit the row. A retirement timeout reports a fatal failure
and still joins the writer, keeping shutdown from releasing the process lock under it.

## The original decision

## Why

- `MicrosoftContainer.Dispose()` and its scopes' `Dispose()` block on `DisposeAsync` for components that are only
  `IAsyncDisposable`. That blocking holds a thread, which Compze.Tessaging and Compze.Threading have just stopped doing.
- Scope disposal runs inside async code: the async overloads of `IScopeFactoryUnitOfWorkRunner`, and the inbox's
  handling loop. There a truly async disposal parks a pool thread, which is how the starvation of 2026-11-12 came about.
- A caller blocked on a thread that the disposal needs deadlocks.
- Deskmancer hit it. Its UI thread blocked in `MicrosoftContainer.Dispose()`. Meanwhile Microsoft's `DisposeAsync`,
  once one disposal didn't complete synchronously, disposed the rest of the graph on the thread pool.
  - That disposal was most likely Compze.Tessaging's `TeventObservationDispatcher`. The Deskmancer session found it, by
    reading the code; it hasn't been run.
  - Since 2026-11-12 (2969672b9, released in Compze.Tessaging 0.6.4 and 0.7.0) the dispatcher is `IAsyncDisposable`
    too, and drains its observer queues asynchronously. Before, it was only `IDisposable`, and the drain blocked on the
    calling thread.
  - Microsoft's `DisposeAsync` prefers a component's `DisposeAsync`. So a drain with work left let the rest of the graph
    be disposed on the pool.
- How it came about: two specifications in `When_resolving_a_tracked_transient`,
  `async_disposable_only_instances_are_disposed_when_container_is_disposed` and
  `async_disposable_only_instances_are_disposed_when_scope_is_disposed`, pin a synchronous `Dispose` that disposes
  async-only components. They were added on 2026-03-07 as missing tests, and the adapters were then written to pass
  them. Nothing records a decision on whether a synchronous `Dispose` should accept such components.

## What the underlying containers did in November

Decompiled 2026-11-14, from the versions Compze uses:

- **Microsoft.Extensions.DependencyInjection 9.0.9:** `ServiceProviderEngineScope.Dispose()` throws
  `InvalidOperationException` at the first async-only service, leaving the services it hasn't reached undisposed. Its
  `DisposeAsync` continues with `ConfigureAwait(false)` after the first `DisposeAsync` that doesn't complete
  synchronously.
- **Autofac 8.3.0:** `Disposer.Dispose` writes a trace warning, blocks on `Task.Run(DisposeAsync)`, and carries on on the
  calling thread.

Compze also had adapters for DryIoc and LightInject, which couldn't dispose async-only components at all. Compze dropped
them on 2026-12-05.

The later lifecycle design is in [one-lifecycle-for-the-engine.md](../../src/Compze.Tessaging/dev_docs/DONE/one-lifecycle-for-the-engine.md).
