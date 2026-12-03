# Synchronous calls run only synchronous handlers, and a taggregate's exactly-once tevents publish synchronously

Design for topics `475f0f43cf5e4d8a8340058093a45a76` and `1072e44eed7d471b9258b1dda96f180d`, 2026-12-03, on branch
`synchronous-publishing`. Both were approved by Magnus; this design waits for compze-owner-rep's go before any product code.

**A synchronous call runs a handler only if the handler was registered in its synchronous form. Meeting one registered
in its asynchronous form, it fails before any handler runs, saying to make the asynchronous call or register the
synchronous form. `IUnitOfWorkTeventPublisher.Publish` gets a synchronous path for exactly-once tevents, down to
synchronous SQL in the caller's transaction, so `TaggregateUnitOfWork.Dispatch` publishes every tevent with `Publish`,
and the bridge goes. The rows, the transaction and their order stay exactly as they are: only the thread that writes them
changes, and on PostgreSQL one multi-statement command becomes two commands.**

The two approved items together have one consequence that neither topic states, and which needs a yes: a taggregate
publishes synchronously, so every participation handler of an exactly-once tevent that a taggregate raises must be
synchronous, and exactly-once tevent handlers have no synchronous form today. They get one. See
[Needs a decision](#needs-a-decision).

## The rule

A synchronous call runs only synchronous handlers. A handler is synchronous when it was registered through a synchronous
form, such as `ForTuery((MyTuery tuery) => ...)` returning the result, and asynchronous when it was registered through a
form whose handler returns a `Task`, whether or not that task happens to be complete when it returns. Deciding by the
registration, not by the task, makes the failure the same every time, under load or not: a check on the task would fire
only when the handler really awaits something, which is what removed `SyncOrAsync` in 2024 (see
`dev_docs/TODO/synchronous-paths-that-need-a-free-thread-pool-thread.md`).

An asynchronous call runs either kind: a synchronous handler runs on the calling thread, as it does today.

**Where it fails: at the call, before any handler runs.** No registration knows which kind of call will reach its
handler: a strictly-local tuery is executed by `Execute` and `ExecuteAsync` alike, a tevent is published by `Publish`
and `PublishAsync` alike, and a remotable tuery is reached by a remote endpoint, whose server runs it asynchronously, and
by the endpoint's own synchronous `Get`. So the check is at the call, and it looks at every handler the call would run
before it runs the first. It depends on the registration alone, so it fails the first time the code runs, in a
specification as in production.

The failure is an `InvalidOperationException` from Compze.Contracts' state assertion, as other misuse is. A consumer
can't recover from it at run time: the fix is a change to the code. Its message, for one surface:

> `MyStrictlyLocalGreetingTuery`'s handler was registered in its asynchronous form, and
> `ILocalTypermediaNavigatorSession.Execute` is synchronous. A synchronous call runs only synchronous handlers: waiting for
> an asynchronous one needs a free thread-pool thread, and stalls while the pool is busy. Call `ExecuteAsync`, or register
> the handler in its synchronous form.

## What changes for each surface

| Surface | Today | After |
|---|---|---|
| `ILocalTypermediaNavigatorSession.Execute`, its three forms | blocks on the handler's task (`GetAwaiter().GetResult()`) | runs a synchronous handler on the calling thread; refuses an asynchronous one |
| `IIndependentLocalTypermediaNavigator.Execute`, its three forms | calls the session's `Execute` inside its own scope or unit of work | the same, so the same rule |
| `IUnitOfWorkTeventPublisher.Publish` | refuses an exactly-once tevent; blocks on participation's handlers | runs every tevent kind; runs synchronous participation handlers on the calling thread; refuses when any matching participation handler is asynchronous; writes an exactly-once tevent's outbox rows with synchronous SQL |
| `IIndependentTeventPublisher.Publish` | runs the publisher's `Publish` in its own unit of work | the same, so the same rule, and it publishes exactly-once tevents too |
| `TaggregateUnitOfWork.Dispatch`, which both the tevent store and the memory image state store call | `PublishAsync(...).GetAwaiter().GetResult()` for an exactly-once tevent, "the one deliberate bridge"; `Publish` for the rest | `Publish` for every tevent |
| `IRemotableTypermediaNavigator.Get` and `Post`, and `NavigationSpecification.NavigateOn`, to a type the endpoint serves itself (`TypermediaLoopback`) | blocks on the asynchronous loopback (`ResultUnwrappingException`) | a synchronous loopback: the handler runs on the calling thread, through the same admission, deadline and failure classification as now; an asynchronous handler is refused before the request is built |
| The same calls to a type another endpoint serves | synchronous throughout since Compze.Tessaging 0.21.2-alpha | unchanged: the handler runs on that endpoint, which runs any handler |
| Every asynchronous call | awaits any handler | unchanged |

Of the `todo:urgent` waits the backlog lists, this removes the three in `LocalTypermediaNavigatorSession`, the one in
`UnitOfWorkTeventPublisher`, the one in `TaggregateUnitOfWork` and the one in `TypermediaLoopback`.

## Inside: how a handler knows it is synchronous

Each sync form of a public registrar is now a default interface method that wraps the handler in a completed `Task` and
calls the asynchronous form, so by the time the roster has it, the difference is gone. Instead:

- **The sync forms become members that Compze's registrars implement,** without a default body, and record the handler
  as synchronous: `IBestEffortTeventHandlerRegistrar.ForTevent(Action<TTevent, IUnitOfWorkResolver>)`,
  `ITypermediaTommandHandlerRegistrar.ForTommand(Action<TTommand, IUnitOfWorkResolver>)` and its form with a result,
  `ITueryHandlerRegistrar.ForTuery(Func<TTuery, IScopeResolver, TResult>)`, and the new exactly-once tevent form below.
  The extension classes (`ITueryHandlerRegistrarCE` and the others) already route each synchronous overload, with its
  dependencies, to these, so they need no change.
- **Each handler the `TessageHandlerRoster` holds knows whether it is synchronous:** it can run synchronously only if it
  is, and asynchronously either way.
- **`TessageHandlerExecutor` gets a synchronous form of each `Execute…Async`,** which asserts first that every handler it
  is about to run is synchronous, then runs them on the calling thread. `TypermediaHandlerExecutor` likewise, for the
  loopback, with its retry of a failed tommand handler, up to five attempts, each in a unit of work of its own.

## A synchronous publish, step by step

What `Publish` does, in the caller's unit of work, whose transaction is T. The order is today's order, step for step:

1. Assert that there is a T and that the engine hasn't stopped.
2. Look up the participation handlers matching the tevent's wrapper type, and **assert that every one is synchronous**:
   the new step.
3. Choose the remote delivery the tevent's type demands, and validate it (`RemoteDeliveryFor`): in memory, and synchronous
   already.
4. Queue the tevent for the observers at T's commit (`TeventObservationDispatcher.QueueAtTheCommitOf`): synchronous
   already.
5. Run the participation handlers, in registration order, in T, on the calling thread.
6. For an `IExactlyOnceTevent`, the outbox's synchronous `PublishTransactionally`:
   1. the subscribers: the peer registry's remembered peers subscribing to the tevent (`IPeerRegistry.SubscriberIdsFor`),
      in memory, under its monitor, synchronous already;
   2. `ITessageStorage.SaveTessage`: serialize the tevent, then a `TransactionScope` on the calling thread, which joins T,
      around the SQL layer's new synchronous `IOutboxSqlLayer.SaveTessage`:
      1. intern the tevent's type id before taking a connection, as now (`ITypeIdInterner.GetOrInternId` is synchronous
         already);
      2. for each receiver, in `EndpointId` order, upsert the pair's counter row, which assigns the receiver's sequence
         number: one statement and one command each, as now;
      3. insert the tessage row, and one dispatching row per receiver with its sequence number;
   3. register T's commit hook, which enqueues the saved tessage on each of those receivers' live connections at its
      sequence number (`OnCommittedSuccessfully`): as now.
7. For a best-effort remotable tevent, `PublishBestEffort`, synchronous already.

The four SQL layers each get a synchronous `SaveTessage` beside `SaveTessageAsync`, the two sharing the code that builds
each command and differing in how they run it. The connection pools' synchronous `UseCommand` already exists, and the
tevent store's synchronous writes already use it inside the caller's transaction.

**PostgreSQL:** today's insert of step 6.2.3 is one command of 1 + N statements, the tessage row and one row per receiver.
Npgsql sends a command's statements after the first from the thread pool, so a synchronous command of several statements
needs a free pool thread: the check on branch `specifications-with-the-pool-held` (`CompzeNpgsqlCommand`) refuses one. It
becomes two commands, each one statement: the tessage row, then every dispatching row in one `INSERT … VALUES (…), (…)`.
The asynchronous path changes the same way, so each provider has one shape of SQL. That costs the asynchronous path one
more round trip per publish. The other three providers' SQL doesn't change: SQL Server's counter batch and MySQL's and
SQLite's multi-statement inserts carry no such trap that we know of.

`IUnitOfWorkTeventPublisher.PublishAsync` keeps its asynchronous path, apart from that PostgreSQL change.

## Exactly-once in order: what changes, and what doesn't

Compze guarantees exactly-once, in-order delivery between each pair of endpoints. What holds it, before and after:

| What the guarantee rests on | Before | After |
|---|---|---|
| **The rows a publish writes** | one tessage row; one dispatching row per remembered subscriber, with its sequence number; each subscriber's counter row advanced by one | the same rows, with the same values |
| **One transaction** | the caller's T, joined by the storage's `TransactionScope` and by the transaction-affine connection | the same T, joined by a `TransactionScope` on the same thread, through the same connection: the rows commit or roll back with the caller's other effects |
| **Sequence order is commit order, per pair** | the counter row's lock, taken by the upsert in T and held to T's end; on SQLite, the database's write lock | the same statement on the same connection takes the same lock, whichever thread runs it |
| **No deadlock between publishes** | counter rows locked in `EndpointId` order | the same order |
| **Nothing leaves before commit** | the commit hook enqueues; a connection that registers later reads the rows in its backlog | the same hook |
| **The order of one unit of work's publishes** | the bridge blocked until `PublishAsync` had written the rows, so each tevent's rows were written before the next tevent was published | `Publish` returns once its rows are written, so the same |
| **Participation before the outbox** | handlers in T, then the rows | the same |
| **Choosing the subscribers** | the registry's remembered peers, in memory | the same |

So the only differences are the thread that runs the SQL, the caller's instead of pool continuations, and on PostgreSQL
the split of one command into two, which writes the same rows in the same transaction, the tessage row first, as now.
No order the guarantee relies on depends on either. The receiving side, the inbox, doesn't change at all.

A publish that fails part way, such as on an asynchronous handler or a failing insert, throws inside T, which the caller
then rolls back: as today. The new assertion runs before any handler or any SQL.

## The synchronous loopback

A synchronous `Get` or `Post` to a type the endpoint serves itself goes through `TypermediaLoopback`, which executes it as
the transport server would a request that arrived over the wire, so a remotable API behaves the same wherever it is
served. Today it waits for the asynchronous loopback. After:

- **Refused before anything else** when the type's handler is asynchronous, from the roster, before the request is built.
- **Otherwise the same steps, synchronously:** the request is serialized and validated as now; `TransportRequestHandlerMap`
  gets a synchronous loopback dispatch with the same admission, so stopping the endpoint still drains it, the same
  deadline check, and the same classification of failures into a `TransportResponse`, shared with the asynchronous
  dispatch; Typermedia's request handlers get synchronous forms of their three kinds; the reply is decoded as now.
- **The handler's token:** today the executing side's lifetime (`RemoteCallLifetime.OfAnExecution`) cancels on the
  thread pool, so that code a handler registers on its token never runs on the `PoolFreeTimer`'s thread, and its
  `DisposeAsync` waits for that cancellation. A synchronous loopback needs a lifetime that keeps the first property
  without the pool: one that, when the call ends early, cancels on a thread of its own, started then, and whose `Dispose`
  joins that thread. A call that ends normally starts no thread.
- **Cancelling it:** the handler runs on the caller's thread, so a caller that cancels a synchronous loopback call waits
  for the handler to return, or to give up on its token. The asynchronous loopback stops waiting at once, and leaves the
  handler running. Both end with the `RemoteCallCanceledException` they end with today.

## What a consumer meets

**Breaking:**

- **A synchronous call whose handler is asynchronous fails** at the call, before any handler runs: the navigators'
  `Execute`, the publishers' `Publish`, and the remotable navigator's `Get` and `Post` to a type the endpoint serves
  itself. The fix: make the asynchronous call, or register the handler in its synchronous form.
- **A taggregate's tevents need synchronous participation handlers** in the taggregate's own endpoint: a taggregate
  publishes synchronously, from its constructors and domain methods, so an asynchronous participation handler of its
  tevents fails the taggregate's publish, and the unit of work rolls back. Handlers on other endpoints, run by their
  inboxes, may stay asynchronous. In the AccountManagement sample, `EmailToAccountMapper.UpdateMappingWhenEmailChanges`
  and `AccountStatistics.MaintainStatisticsWhenRelevantTeventsAreReceived` are such handlers, and become synchronous,
  using the navigator session's `Execute`.
- **Where a remotable type is served now decides whether a synchronous call may reach an asynchronous handler:** served by
  another endpoint, it may; served by the calling endpoint itself, it may not.

**Not breaking:**

- `Publish` of both publishers publishes exactly-once tevents, which it refused.
- Asynchronous calls, and synchronous calls to other endpoints, behave as now.

**Not affected, as far as a search of their sources shows:** JAStudio's participation handlers and Deskmancer's tevent
and tuery handlers are all registered in synchronous forms, and JAStudio's other tevent handlers are observers, which this
doesn't touch.

**Public C#:**

```csharp
public interface IExactlyOnceTeventHandlerRegistrar
{
   //existing: the two asynchronous forms

   ///<summary>The synchronous form of ForTevent: a handler that a synchronous publish, such as a taggregate's, can run.</summary>
   IExactlyOnceTeventHandlerRegistrar ForTevent<TTevent>(Action<TTevent, IUnitOfWorkResolver> handler, HandlingOrder order = HandlingOrder.AsAdmitted, TimeSpan? transactionTimeout = null) where TTevent : ITevent;
}

public static class IExactlyOnceTeventHandlerRegistrarCE
{
   //new: Action<TTevent>, Action<TTevent, TDependency1>, … up to 15 dependencies, mirroring its asynchronous overloads,
   //as IBestEffortTeventHandlerRegistrarCE has them for best-effort handlers.
}
```

- The existing synchronous forms of `IBestEffortTeventHandlerRegistrar`, `ITypermediaTommandHandlerRegistrar` and
  `ITueryHandlerRegistrar` lose their default bodies. Every call compiles as before; only a consumer's own class
  implementing one of these interfaces would break, and they are Compze's to implement.
- The documentation of `IUnitOfWorkTeventPublisher`, `IIndependentTeventPublisher`, `ILocalTypermediaNavigatorSession`,
  `IIndependentLocalTypermediaNavigator`, `IRemotableTypermediaNavigator` and the registrars states the rule, in place of
  "Synchrony follows the type" and "exactly-once kinds are async end to end". So do compze.net's pages that say it:
  Tessaging's "In one process", Typermedia's "In one process" and "Navigating", and Teventive's "Taggregate stores".

## Needs a decision

1. **Exactly-once tevent handlers get a synchronous form, and `Publish` publishes exactly-once tevents.** Recommended. It
   reverses the principle "exactly-once kinds are async end to end" (`dev_docs/tessaging.md`), as the approved
   synchronous publish of a taggregate's exactly-once tevents already does in its first half: without the synchronous
   form, an exactly-once tevent that a taggregate raises could have no participation handler in its own endpoint at all.
   Letting `Publish` publish them gives a consumer's own synchronous unit of work what a taggregate's gets; keeping the
   refusal would leave the capability to taggregates alone, for no reason the code has any more.
2. **While at it, the synchronous best-effort form takes `order` and `transactionTimeout`** as its asynchronous form and
   the new exactly-once form do. Recommended, as the member is being changed anyway; optional.

## Considered, and not done

- **Failing at registration.** True only where one kind of call reaches a handler. A near case: an endpoint that stores a
  taggregate type, with an asynchronous participation handler subscribed to its tevents. Even there it isn't certain that
  the taggregate publishes a tevent of the subscribed type, and checking it would couple Tessaging's roster to Teventive's
  stores. The check at the call fails just as surely, the first time the code runs.
- **Running a taggregate's asynchronous handlers later in the unit of work,** at an asynchronous point before the commit.
  It would change when handlers run relative to the taggregate's cascade, which a handler may rely on, and a synchronous
  unit of work has no such point.
- **Running an asynchronous handler synchronously when its task is already complete.** The `SyncOrAsync` trap: it fails
  only under contention.

## What stays as it is

- **On Linux, a synchronous call to a server database still waits for a pool thread to receive its answer,** once its
  connection's socket has been used asynchronously: .NET's sockets, not Compze (topic `f524b819fa394b3895c9023481a26c01`).
  This change removes Compze's own wait, and leaves that one, as every synchronous unit of work has it. The pool-held
  specifications skip those combinations on Linux (`TheLinuxSocketRace`).
- **`IUnitOfWorkTommandSender`** has no synchronous form, so no synchronous call runs an exactly-once tommand's handler.
- **Observers** run off the publisher's thread, after commit, and aren't touched.
- **The `bug:` comments on `Outbox`** about the router stopping between the save and the commit stand as they are.

## How the specifications prove it

Each increment's specifications fail first:

- **The refusals:** for each surface, a synchronous call whose handler awaits fails at once, with the message, and runs no
  handler. Today each one runs, or stalls with the pool held.
- **With every thread-pool thread held** (`EveryThreadPoolThreadHeld`), each surface with synchronous handlers finishes:
  the navigators, the publishers, a taggregate's exactly-once tevent on every SQL layer (today stalls on the three server
  databases), and the synchronous loopback, including a deadline that passes during the handler, which must end the call
  on time.
- **A synchronous `Publish` of an exactly-once tevent** reaches a subscriber on another endpoint, on every SQL layer: today
  it is refused.
- **In order:** several exactly-once tevents published synchronously, in one unit of work and across several, arrive at a
  subscriber in publish order, beside today's asynchronous specification of it.

**Coordination:** the haigent on branch `specifications-with-the-pool-held` (aigent `d79a0cc42b4f460a98dfd27e61a33681`)
has written skipped specifications of these stalls, in namespaces named `…WithEveryThreadPoolThreadHeld`, with a code
policy that keeps pool-held specifications there. Mine go in such namespaces too. Its specifications whose handlers await
expect the handler's result; after this change those calls are refused, so once its branch has merged, I change them to
expect the refusal, and un-skip its taggregate specification.

## Increments

Each builds with no warnings and passes, committed and pushed as it lands:

1. **Registrations remember whether a handler is synchronous.** The registrars implement the synchronous forms, and the
   roster and the executors carry the difference. No behavior changes.
2. **The local navigators:** `Execute` runs synchronous handlers on the calling thread and refuses asynchronous ones.
3. **The publishers' participation:** `Publish` runs synchronous participation handlers and refuses asynchronous ones.
4. **The synchronous loopback.** Items 2 to 4 complete topic `475f0f43cf5e4d8a8340058093a45a76`.
5. **The outbox's synchronous save,** in all four SQL layers, with PostgreSQL's insert split for both paths.
6. **`Publish` publishes exactly-once tevents,** exactly-once tevent handlers get their synchronous form,
   `TaggregateUnitOfWork.Dispatch` loses the bridge, and the sample's two handlers become synchronous. Items 5 and 6
   complete topic `1072e44eed7d471b9258b1dda96f180d`.
7. **The documentation:** the interfaces', compze.net's pages, `dev_docs/tessaging.md` and
   `dev_docs/tevent-delivery-model.md`, and the backlog document; and the changelogs.
