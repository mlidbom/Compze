# Tessaging in one process: the LocalTessagingEngine

Many applications need Tessaging only inside one process: tevents that decouple the parts of an application from each
other, published by one part and handled by the others. For that, a container composes the LocalTessagingEngine, and
nothing else: there is no endpoint, no transport and no host, and everything but observation runs on the caller's
thread.

## Composing the engine

The engine is composed into a container in one block, which declares every handler it will ever have:

[!code-csharp[](in-one-process.cs#usings)]

[!code-csharp[](in-one-process.cs#composing_the_engine)]

- **One engine per container.** Composing a second one fails.
- **The declaration is the only way in.** The engine's handlers are fixed when the container is built: nothing can
  register a handler later.
- **Handlers take what they need.** After the tevent, a handler can take up to 15 dependencies resolved from the unit
  of work delivering it, and the unit of work itself, an `IUnitOfWorkResolver`, can be one of them. For more
  dependencies, resolve them from it. A handler can be synchronous or return a `Task`: see [what publishing does](#what-publishing-does) for which
  publish runs which.

The block declares through an `ILocalTessagingEngineBuilder`, and an [endpoint](endpoints.md)'s builder is one too.
So a method that takes one declares an application's handlers for a container without endpoints and for an endpoint
alike, and they run unchanged when the application later becomes several endpoints:

[!code-csharp[](in-one-process.cs#declaring_in_a_method)]

A container composes the engine from it with `LocalTessagingEngine(AccountHandlers.Declare)`, and an endpoint
declaration calls it from its `Declare` override.

### When the container can't supply what a handler takes

A handler that takes a component nobody registered would fail every time it runs. So the engine checks what every handler
and observer takes, and doesn't run if anything is missing. The error names each such handler, and the path to what is
missing.

- **The check runs the first time the engine is used:** when anything in the container publishes a tevent, navigates,
  creates a dynamic observer or resolves the `ILocalTessagingEngine`, whichever handler that concerns. Building the
  container doesn't run it. An [endpoint](endpoints.md#what-handlers-depend-on) checks the same when it is built.
- **An application finds out as it starts, if it resolves its `ILocalTessagingEngine` there.** It needs it anyway, to stop
  the engine.
- **What isn't checked is the same as for an [endpoint](endpoints.md#what-handlers-depend-on),** such as what a handler
  resolves itself.
- **A test can turn the check off,** when it declares all of an application's handlers to test a part of it: with
  `AllowHandlersWithMissingDependencies()` from Compze.Tessaging.Hosting.Testing, on the engine's builder.

## Publishing tevents

Two interfaces publish tevents. Which one depends on whether the code runs inside a *unit of work*: a scope of the
container paired with a `System.Transactions` transaction, begun together and completed together, so that all its
effects commit or roll back as one.

**Outside any unit of work,** such as in an application's own classes, publish through `IIndependentTeventPublisher`.
It is a singleton, so a class takes it as an ordinary constructor dependency, and each publish runs as a unit of work
of its own:

[!code-csharp[](in-one-process.cs#application_class)]

[!code-csharp[](in-one-process.cs#publishing_independently)]

It rejects publishing within an ambient transaction, since its publish would join that transaction instead of standing
on its own.

**Inside a unit of work,** such as in a handler, publish through `IUnitOfWorkTeventPublisher`. A handler takes it as one
of its parameters; code that begins a unit of work itself resolves it from the unit of work:

[!code-csharp[](in-one-process.cs#publishing_in_a_unit_of_work)]

It rejects publishing without an ambient transaction, since there is no unit of work to publish within.

Both have a `Publish` and a `PublishAsync`, and each publishes every kind of tevent. An `IExactlyOnceTevent`'s publishing
writes to a database within the transaction: `Publish` writes it synchronously, `PublishAsync` asynchronously.

## What publishing does

In the publishing process, a published tevent's handlers *participate* in the publish:

- **They run before `Publish` returns,** on the publisher's thread, within the publisher's transaction.
- **They run in the order they were declared,** whichever types they subscribe to, so a handler may rely on what the
  handlers declared before it did.
- **A handler that throws fails the publish.** The exception reaches the publisher, and the unit of work rolls back,
  with the effects of the handlers that ran before it.
- **A handler may publish tevents in turn,** through the `IUnitOfWorkTeventPublisher` it takes as a parameter; their
  handlers participate in the same unit of work.
- **`Publish` runs only synchronous handlers.** It runs them on the calling thread, and waiting there for a handler that
  returns a `Task` would need a free thread-pool thread, which a busy process doesn't have. So on encountering a handler that
  returns a `Task`, `Publish` fails before any handler runs, saying to call `PublishAsync` or make the handler
  synchronous. `PublishAsync` runs both kinds.
- **A [taggregate](~/docs/concepts.md#taggregate) publishes with `Publish`,** as it raises its tevents, so every handler of a taggregate's tevents in
  its own process is synchronous. A handler declared as a lambda that only throws is taken as one that returns a
  `Task`: declare it as a method instead.

That makes a handler part of the publisher's change: the publisher and its handlers commit together or not at all. A
reaction that should happen only once the change has committed, and should never fail it, is an
[observer](observing-tevents.md) instead.

## Stopping

Stop the engine before disposing the container:

[!code-csharp[](in-one-process.cs#stopping_the_engine)]

- **What stopping does.** From the moment the stop begins, the engine rejects every unit of work that would begin
  publishing through it, and every tommand navigated to it. It waits, without blocking a thread, for the units of work that
  began before to commit or roll back, and for the observers to observe every tevent committed. A stop is final: once
  begun, the engine never runs again, and stopping it again joins that one stop.
- **How long it waits.** After 30 seconds, the stop is forced, and five seconds later `StopAsync` throws a
  `TimeoutException` that names the observers still observing. The stop goes on, and `Stopped` reports how it ended
  once it has. Cancelling the token passed to `StopAsync` forces the stop at once: it doesn't undo it.
- **Not within a unit of work that has published.** Calling `StopAsync` in a unit of work that has published through
  the engine throws at once: the stop would wait for that unit of work, which can't end before the stop does.
- **Observers that publish.** An observer that publishes once the stop has begun is rejected, and its failure reported.
  A dynamic observer whose publications must be done first is ended with `EndAsync` before the stop: see
  [dynamic observers](observing-tevents.md#dynamic-observers).
- **Disposal doesn't stop it.** Once the container has created the engine, disposing the container before the stop
  has finished throws `System.InvalidOperationException`, whether the disposal is synchronous or asynchronous: the
  observers run in scopes of the container, which can't begin them once its disposal has begun. What the observers had
  yet to observe is dropped, and the exception says how much. The container still disposes its other components.
- **In a generic host.** A host given the container through `MicrosoftServiceProviderFactory` or
  `CompzeAutofacServiceProviderFactory` disposes the container as the host is disposed. Stop the engine as the host
  stops, in a hosted service of your own whose `StopAsync` awaits `ILocalTessagingEngine.StopAsync`: the host stops its
  hosted services before it disposes the container.
- **Synchronous disposal.** Once the engine has stopped, the container disposes its components on the calling thread,
  unless one of them requires asynchronous disposal: then it throws `System.InvalidOperationException` and leaves
  everything intact, and you can still await `IAsyncDisposable.DisposeAsync`.
- **A fatal failure stops it.** A failure in the engine's own machinery that it can't go on from, such as the queue of
  an observer failing outside the observer's call, stops the engine at once. Publishing then fails with that failure as
  its cause, and `Stopped` faults with it. What happens to the process then is the application's to decide.

## What a container without endpoints doesn't have

A tevent published in a container with no endpoint reaches the handlers in that container, and only them. Sending an
exactly-once tommand takes an exactly-once [endpoint](endpoints.md): `IUnitOfWorkTommandSender` and
`IIndependentTommandSender` are registered by those endpoints, not by the engine.

The engine also executes strictly-local tueries and tommands, through `ILocalTypermediaNavigatorSession` and
`IIndependentLocalTypermediaNavigator`: see [Typermedia](~/Compze/Tessaging/Typermedia/_docs/introduction.md).
