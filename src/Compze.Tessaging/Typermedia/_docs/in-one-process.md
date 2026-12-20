# Typermedia in one process

An API needn't cross processes. Strictly-local tueries and tommands are executed in the process that declares their
handlers, starting on the caller's thread: nothing is serialized and no endpoint is needed. The LocalTessagingEngine of
[Tessaging in one process](~/Compze/Tessaging/_docs/in-one-process.md) executes them.

## Strictly-local tueries and tommands

An application's account settings, as a resource with two forms:

[!code-csharp[](in-one-process.cs#strictly_local_tessages)]

A strictly-local tuery names its own type as its first type argument. Strictly-local tueries and tommands never leave
their process: the remotable navigator doesn't take them. So they need no type identities, and their resources need not be
serializable.

## Declaring the handlers

Typermedia handlers are declared in the engine's composition block, under a verb of their own beside
`RegisterTessageBusHandlers`:

[!code-csharp[](in-one-process.cs#composing)]

After the tuery or tommand, a synchronous or asynchronous handler can take up to 15 dependencies. The engine resolves
them from the tuery's scope or the tommand's unit of work. For more dependencies, take an `IScopeResolver` for a tuery
or an `IUnitOfWorkResolver` for a tommand as the second parameter and resolve them there. In an endpoint, declare the
same handlers in the `RegisterTueryHandlers` and `RegisterTypermediaTommandHandlers` overrides.

## Executing them

Two navigators execute them, as two publishers publish tevents. Which one depends on whether the code runs inside a
unit of work.

**Outside any unit of work,** such as in an application's own classes, execute through
`IIndependentLocalTypermediaNavigator`. It is a singleton: a class takes it as an ordinary constructor dependency. It
executes each tommand as a unit of work of its own, committed when the call returns, and each tuery in a scope of its
own, with no transaction:

[!code-csharp[](in-one-process.cs#executing_independently)]

It rejects an execution within an ambient transaction, where its execution would join that transaction instead of
standing on its own.

**Inside a unit of work,** such as in a handler, execute through `ILocalTypermediaNavigatorSession`, resolved from the
unit of work. A tommand executes within the caller's transaction, and commits or rolls back with it; executing one with
no transaction fails. A tuery executes in the caller's scope, so what it reads is consistent with what the caller has
written:

[!code-csharp[](in-one-process.cs#executing_in_a_unit_of_work)]

A handler's exception reaches the caller as it was thrown, and the handler isn't run again.

## Executing asynchronously

Each navigator has `ExecuteAsync` beside each `Execute`, with the same semantics, for callers that are asynchronous
themselves, such as an ASP.NET Core route or an asynchronous handler. A tommand's unit of work commits before the task
completes, and the caller's transaction flows across the handler's awaits:

[!code-csharp[](in-one-process.cs#executing_asynchronously)]

`Execute` runs the handler on the calling thread, and so runs only a synchronous handler: waiting there for one that
returns a `Task` would need a free thread-pool thread, which a busy process doesn't have. On encountering a handler that returns
a `Task`, `Execute` fails before the handler runs, saying to call `ExecuteAsync` or make the handler synchronous.
`ExecuteAsync` runs both kinds.

## Cancelling

Each call takes a cancellation token, and passes it to the handler. A handler that takes a `CancellationToken`, after the
scope or the unit of work, such as `async (tommand, unitOfWork, cancellationToken) => ...`, can give up when the caller
cancels. A call whose token is already cancelled runs no handler.

`IIndependentLocalTypermediaNavigator` commits a tommand's unit of work only if the token is still uncancelled once the
handler has returned, so a cancelled call commits nothing, even when its handler ignored the token. Through
`ILocalTypermediaNavigatorSession`, what the handler did commits or rolls back with the caller's own unit of work. Either
way, a cancelled call throws an `OperationCanceledException`.

While a handler awaits, `ExecuteAsync` blocks no thread. What a handler does synchronously runs on the thread it is on,
and so does a tommand's commit: System.Transactions commits synchronously. A synchronous handler holds its thread for its
whole run, through either call.

## Local or remote is the type's

A tuery or tommand is either strictly local or remotable, and each navigator takes only its own kind: the compiler
rejects a remotable tuery on a local navigator, and a strictly-local one on the remotable navigator. The difference is one of
consistency: a strictly-local tommand commits with its caller's transaction, and a remotable one, which can't, commits in
a unit of work of its own, or, when it is a non-transactional tommand, runs outside any: see
[Serving the API](declaring-an-api.md#serving-the-api).

A remotable API serves its own endpoint as well: the remotable navigator executes the types its own endpoint serves there,
without the wire, as another endpoint would execute them. So an API that may move to another endpoint is declared
remotable from the start, and moving it changes nothing for the code that navigates it, navigation specifications
included. Moving a strictly-local API out of its process changes its types, and the compiler then shows every call that
relied on joining its caller's transaction.
