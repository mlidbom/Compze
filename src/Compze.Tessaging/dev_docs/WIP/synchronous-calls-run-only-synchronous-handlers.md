# Synchronous calls run only synchronous handlers, and a taggregate's exactly-once tevents publish synchronously

Design for topics `475f0f43cf5e4d8a8340058093a45a76` and `1072e44eed7d471b9258b1dda96f180d`, 2026-12-03, on branch
`synchronous-publishing`. Both were approved by Magnus. compze-owner-rep gave the go on this design the same day, with
the decisions recorded under [Decided](#decided).

**A synchronous call runs a handler only if the handler was registered in its synchronous form. Meeting one registered
in its asynchronous form, it fails before any handler runs, saying to make the asynchronous call or register the
synchronous form. `IUnitOfWorkTeventPublisher.Publish` gets a synchronous path for exactly-once tevents, down to
synchronous SQL in the caller's transaction, so `TaggregateUnitOfWork.Dispatch` publishes every tevent with `Publish`,
and the bridge goes. `IUnitOfWorkTommandSender` gets a synchronous `Send` the same way. The rows, the transaction and
their order stay exactly as they are: only the thread that writes them changes, and on PostgreSQL one multi-statement
command becomes two commands.**

The two approved items together have two consequences that neither topic stated, both decided since:

- **A taggregate publishes synchronously,** so every participation handler of a tevent that a taggregate raises must be
  synchronous, in the taggregate's own endpoint. Exactly-once tevent handlers had no synchronous form. They get one.
- **Such a handler often sends an exactly-once tommand,** and `IUnitOfWorkTommandSender` had only `SendAsync`. The
  tooling's hub has three such handlers. Without a synchronous `Send`, code reacting synchronously to a taggregate would
  have no way to send one. It gets one, with a synchronous form of the exactly-once tommand handler for the tommands it
  runs inline.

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
and `PublishAsync` alike, an exactly-once tommand is sent by `Send` and `SendAsync` alike, and a remotable tuery is
reached by a remote endpoint, whose server runs it asynchronously, and by the endpoint's own synchronous `Get`. So the check is at the call, and it looks at every handler the call would run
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
| `IUnitOfWorkTommandSender.Send`, new | only `SendAsync` | sends an exactly-once tommand synchronously, by the same three paths as `SendAsync`; refuses an inline handler that is asynchronous |
| `IIndependentTommandSender.Send`, new | only `SendAsync` | runs the sender's `Send` in a unit of work of its own |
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
  `ITueryHandlerRegistrar.ForTuery(Func<TTuery, IScopeResolver, TResult>)`, and the new exactly-once tevent and tommand
  forms below.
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
2. Choose the remote delivery the tevent's type demands, and validate it (`RemoteDeliveryFor`): in memory, and synchronous
   already.
3. Queue the tevent for the observers at T's commit (`TeventObservationDispatcher.QueueAtTheCommitOf`): synchronous
   already.
4. Look up the participation handlers matching the tevent's wrapper type, and **assert that every one is synchronous**:
   the new step, in `TessageHandlerExecutor.ExecuteTeventHandlers`, before it runs the first. A refused publish throws in T,
   which the caller rolls back, and the observation queued at its commit with it.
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

## A synchronous send, by each of its paths

`IUnitOfWorkTommandSender.Send` takes the path `SendAsync` takes, chosen the same way, by the endpoint's
`TessageHandlerRoster`: a deferred handler on this endpoint, a handler on this endpoint run inline, or a handler elsewhere.
Each step below is today's step of `SendAsync`, in the same order, run on the calling thread, in the caller's unit of
work, whose transaction is T. Its token works as `SendAsync`'s does: before the rows are written it gives the send up,
which throws `OperationCanceledException` and rolls T back.

**Deferred: the endpoint's own inbox handles it after T commits** (`IInbox.AdmitTommandSentToItself`, new):

1. Assert the tommand is valid to execute here.
2. Begin the admission: in memory, under the inbox coordinator's monitor, asserting the endpoint has started and hasn't
   stopped. Register T's hooks: on commit, the admitted tommand may be handled; otherwise, its place in the line is
   withdrawn. As now.
3. Serialize the tommand as its row will hold it, as now.
4. The SQL layer's new synchronous `IInboxSqlLayer.SaveTessageSentToItself`, in T: advance the endpoint's stream to itself
   by one, whose row lock is held to T's end; read the sequence number it now has; insert the inbox row at that number.
   Three commands of one statement each, as now on every provider.
5. Take a place in the line, waiting for T's commit: in memory, as now.

| What exactly-once in order rests on | `SendAsync` | `Send` |
|---|---|---|
| The rows | the stream-to-itself row advanced by one; one inbox row at that sequence number | the same |
| One transaction | T, joined by `TransactionScopeCe` and the transaction-affine connection | the same T, on the calling thread |
| Sequence order is commit order | the stream-to-itself row's lock, held to T's end | the same lock, taken by the same statement |
| Handled only after commit | T's hooks release or withdraw the place in the line | the same hooks |
| Recovery after a crash | the inbox's recovery scan reads the unhandled rows in admission order | the same rows, so the same |

**Inline: the handler runs in T, now** (the consistency law: in-boundary is immediate and transactional):

1. Assert the tommand is valid to execute here.
2. Assert the handler is synchronous, then run it on the calling thread, in T.

Nothing is written for the delivery: one transaction, no machinery, exactly-once by construction, as now. Only the thread
changes. The handler needs the new synchronous form of `IExactlyOnceTommandHandlerRegistrar.ForTommand`.

**Remote: a handler on another endpoint, through the outbox** (`IOutbox.SendTransactionally`, new):

1. Assert the tommand is valid to send to another endpoint.
2. Bind the receiver: the live handler if there is one, or the sole remembered one, the preference order the bind has now.
   With neither, wait, at most the endpoint's handler-availability patience, as `SendAsync` does. `Send` waits on the
   router's monitor (`TessagingRouter.TryAwaitConnectionsOrPeerMemorySatisfying`, which the synchronous remote calls
   added), a blocking wait that a recorded advertisement or connection wakes, with no pool thread. When the patience runs
   out it throws what `SendAsync` throws: `NoHandlerForTessageTypeException`, or `MultipleHandlersForTessageTypeException`.
3. `ITessageStorage.SaveTessage`, shared with the synchronous publish: the receiver's counter row upserted, assigning its
   sequence number; the tessage row and its one dispatching row inserted. On PostgreSQL, the same two commands as for a
   publish.
4. Register T's commit hook, which enqueues the tommand on the bound receiver's live connection, if it is still the live
   one: as now.

| What exactly-once in order rests on | `SendAsync` | `Send` |
|---|---|---|
| Binding to one receiver at send | the bind above, before any row | the same bind, in the same order |
| The rows | one tessage row; one dispatching row with the bound receiver's sequence number; its counter row advanced by one | the same |
| One transaction, sequence order, deadlock freedom, nothing before commit | as for a publish, above | as for a publish |

The bind's wait is the one place `Send` waits for something other than its own SQL, and it waits for an event outside
the caller's control, a peer connecting or an advertisement being recorded, never for work it started itself. On SQLite
the wait is as safe as `SendAsync`'s, for the reason `Outbox.SendTransactionallyAsync` gives: what satisfies it doesn't
need the domain database's write gate that T holds.

`IIndependentTommandSender.Send` runs `IUnitOfWorkTommandSender.Send` in a unit of work of its own, which commits once
the send has returned, as its `SendAsync` does. The token is checked before the send starts, and the bind's wait for a
receiver ends with it; a token cancelled after the send has returned doesn't stop the commit, in either form.

## The synchronous loopback

A synchronous `Get` or `Post` to a type the endpoint serves itself goes through `TypermediaLoopback`, which executes it as
the transport server would a request that arrived over the wire, so a remotable API behaves the same wherever it is
served. Before this change it waited for the asynchronous loopback. As built:

- **Refused before anything else** when the type's handler is asynchronous, from the roster, before the request is built:
  `SynchronousCall.Get` and `SynchronousCall.Post` name the call and say to call `GetAsync` or `PostAsync`.
- **Otherwise the same steps, synchronously:** the request is serialized and validated as now; `TransportRequestHandlerMap`
  gets a synchronous loopback dispatch with the same admission, so stopping the endpoint still drains it, the same
  deadline check, and the same classification of failures into a `TransportResponse`, shared with the asynchronous
  dispatch; Typermedia's request handlers get synchronous forms of their three kinds; the reply is decoded as now.
- **The handler's token:** today the executing side's lifetime (`RemoteCallLifetime.OfAnExecution`) cancels on the
  thread pool, so that code a handler registers on its token never runs on the `PoolFreeTimer`'s thread, and its
  `DisposeAsync` waits for that cancellation. A synchronous loopback needs a lifetime that keeps the first property
  without the pool: one that, when the call ends early, cancels on a thread of its own, started then, and whose `Dispose`
  joins that thread. A call that ends normally starts no thread. Built as `RemoteCallLifetime.OfASynchronousExecution`;
  its `Dispose` refuses a lifetime that cancels on the pool, and `DisposeAsync` one that cancels on a thread of its own.
- **Cancelling it:** the handler runs on the caller's thread, so a caller that cancels a synchronous loopback call waits
  for the handler to return, or to give up on its token. The asynchronous loopback stops waiting at once, and leaves the
  handler running. Both end with the `RemoteCallCanceledException` they ended with before, and a deadline that passes
  during the handler with `TessageOutcomeUnknownException`: specified with every thread-pool thread held, the handler
  waiting on its token.

## What a consumer meets

**Breaking:**

- **A synchronous call whose handler is asynchronous fails** at the call, before any handler runs: the navigators'
  `Execute`, the publishers' `Publish`, the senders' new `Send`, and the remotable navigator's `Get` and `Post` to a type
  the endpoint serves itself. The fix: make the asynchronous call, or register the handler in its synchronous form. A
  handler that is asynchronous only because it sends an exactly-once tommand becomes synchronous by sending it with
  `Send`.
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

**Affected: the tooling's hub** (`~/.claude/src`), whose list went to tooling-with-magnus through compze-owner-rep on
2026-12-03. Three participation handlers of taggregate tevents send an exactly-once tommand asynchronously, and need
`Send`: `IPieceOfWorkTevent.ItsWorktrees.Removed`, `IWorktreeDirectoryCleanupTevent.Tried.Done` and `.FoundGone`, in
`HandlersOfThePiecesOfWork`. Eight synchronous `Execute` calls of strictly-local tommands whose handlers are
asynchronous, six of them in asynchronous methods that can switch to `ExecuteAsync`; and two files of the tooling's
specifications.

**Public C#, new members:**

```csharp
public interface IUnitOfWorkTommandSender
{
   //existing: SendAsync

   ///<summary>Sends <paramref name="tommand"/> within the caller's unit of work, exactly-once, as SendAsync does, on the calling thread:
   /// inline to a handler in this endpoint's roster, which must be registered in its synchronous form; to this endpoint's own inbox
   /// when the handler is deferred; or through the outbox to the endpoint that handles it, waiting for one at most the endpoint's
   /// handler-availability patience.</summary>
   void Send(IExactlyOnceTommand tommand, CancellationToken cancellationToken = default);
}

public interface IIndependentTommandSender
{
   //existing: SendAsync

   ///<summary>Sends <paramref name="tommand"/> as its own unit of work, as IUnitOfWorkTommandSender.Send does within the caller's.</summary>
   void Send(IExactlyOnceTommand tommand, CancellationToken cancellationToken = default);
}

public interface IExactlyOnceTommandHandlerRegistrar
{
   //existing: the two asynchronous forms

   ///<summary>The synchronous form of ForTommand: a handler that a synchronous Send can run inline.</summary>
   IExactlyOnceTommandHandlerRegistrar ForTommand<TTommand>(Action<TTommand, IUnitOfWorkResolver> handler, HandlingOrder order = HandlingOrder.AsAdmitted, TimeSpan? transactionTimeout = null) where TTommand : IExactlyOnceTommand;
}

public interface IExactlyOnceTeventHandlerRegistrar
{
   //existing: the two asynchronous forms

   ///<summary>The synchronous form of ForTevent: a handler that a synchronous publish, such as a taggregate's, can run.</summary>
   IExactlyOnceTeventHandlerRegistrar ForTevent<TTevent>(Action<TTevent, IUnitOfWorkResolver> handler, HandlingOrder order = HandlingOrder.AsAdmitted, TimeSpan? transactionTimeout = null) where TTevent : ITevent;
}

public interface IBestEffortTeventHandlerRegistrar
{
   //changed: the synchronous form takes what its asynchronous form takes
   IBestEffortTeventHandlerRegistrar ForTevent<TTevent>(Action<TTevent, IUnitOfWorkResolver> handler, HandlingOrder order = HandlingOrder.AsAdmitted, TimeSpan? transactionTimeout = null) where TTevent : ITevent;
}

//new in IExactlyOnceTommandHandlerRegistrarCE and IExactlyOnceTeventHandlerRegistrarCE: Action<TTommand> or Action<TTevent>,
//then with 1 to 15 dependencies, mirroring their asynchronous overloads, as IBestEffortTeventHandlerRegistrarCE has them.
```

- The existing synchronous forms of `ITypermediaTommandHandlerRegistrar` and `ITueryHandlerRegistrar` lose their default
  bodies. Every call compiles as before; only a consumer's own class implementing one of these interfaces would break,
  and they are Compze's to implement. The best-effort form's added parameters keep every call compiling, and change its
  signature for code compiled against the old one.
- `IDeferredTommandHandlerRegistrar` keeps only its asynchronous forms: its handlers run only in the endpoint's inbox,
  which runs either kind, so no synchronous call reaches them.
- The documentation of `IUnitOfWorkTeventPublisher`, `IIndependentTeventPublisher`, `IUnitOfWorkTommandSender`,
  `IIndependentTommandSender`, `ILocalTypermediaNavigatorSession`, `IIndependentLocalTypermediaNavigator`,
  `IRemotableTypermediaNavigator` and the registrars states the rule, in place of "Synchrony follows the type" and
  "exactly-once kinds are async end to end". So do compze.net's pages that say it: Tessaging's "In one process",
  Typermedia's "In one process" and "Navigating", and Teventive's "Taggregate stores".

## Decided

Magnus approved the design on 2026-12-03, on topic `1072e44eed7d471b9258b1dda96f180d`, the synchronous `Send` and its public C#
included. By compze-owner-rep, the same day:

1. **Exactly-once tevent handlers get a synchronous form, and `Publish` publishes exactly-once tevents.** It follows from
   the two items Magnus approved: "async end to end" was the wrong rule for a taggregate's own endpoint. The assertion's
   message and every document that states the old rule are corrected.
2. **The synchronous best-effort form takes `order` and `transactionTimeout`:** a public form shouldn't lack what its
   counterpart has.
3. **`IUnitOfWorkTommandSender.Send` and `IIndependentTommandSender.Send`, with all three paths, and the synchronous form
   on `IExactlyOnceTommandHandlerRegistrar`:** the same consequence as the synchronous publish. The remote path's wait for
   a bindable receiver stays bounded, failing as `SendAsync` would. The public C# above goes to Magnus, through
   compze-owner-rep, before the release is prepared.
4. **The changelogs say plainly what a consumer must change:** register the handler in its synchronous form, or call
   asynchronously.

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
- **Deferred tommand handlers** run only in the endpoint's inbox, so no synchronous call runs one.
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
- **A synchronous `Send`,** by each path, on every SQL layer: inline, the synchronous handler's effects commit with the
  sender's; deferred, the endpoint's inbox handles the tommand once the sender commits, and never when it rolls back;
  remote, the tommand reaches the handling endpoint; with no handler anywhere, the send fails when the patience runs out,
  as `SendAsync` does. Each fails first: `Send` doesn't exist yet.
- **In order:** several exactly-once tevents published, and tommands sent, synchronously, in one unit of work and across
  several, arrive in the order they were published or sent, beside today's asynchronous specifications of it.

**Coordination:** the haigent on branch `specifications-with-the-pool-held` (aigent `d79a0cc42b4f460a98dfd27e61a33681`)
has written skipped specifications of these stalls, in namespaces named `…WithEveryThreadPoolThreadHeld`, with a code
policy that keeps pool-held specifications there, and requires each of their facts to make its call through
`EveryThreadPoolThreadHeld`, a refusal's too. Mine go in such namespaces. Its specifications whose handlers await expect
the handler's result; after this change those calls are refused. Agreed with it on 2026-12-03: once its branch is on
main, I change them to expect the refusal, one fact per operation, un-skip its taggregate specification, and change their
rows in `Compze.Tests.Integration/WithEveryThreadPoolThreadHeld/README.md` and its list of the stalls and their causes.
Done the same day, after its branch reached main (c1866ddbf), with a row for the synchronous loopback's specifications.

## Increments

Each builds with no warnings and passes, committed and pushed as it lands. Done ones are marked with their commit:

1. **Registrations remember whether a handler is synchronous.** The registrars implement the synchronous forms, and the
   roster and the executors carry the difference. No behavior changes. *Done: 9eea33792.* Built as `TessageHandler` and
   `TessageHandlerWithResult`, each a handler in the form it was registered in.
2. **The local navigators:** `Execute` runs synchronous handlers on the calling thread and refuses asynchronous ones.
   *Done: 674b31578.* The refusal's message lives in `SynchronousCall`, named by the call's verb and its asynchronous form.
3. **The publishers' participation:** `Publish` runs synchronous participation handlers and refuses asynchronous ones.
   *Done: a34163854,* with one specification fixed after it (6d18d4a40): a lambda that only throws binds to the
   asynchronous registration form, which a taggregate's publish now refuses.
4. **The synchronous loopback.** Items 2 to 4 complete topic `475f0f43cf5e4d8a8340058093a45a76`. *Done: 0f5e140ba,*
   specified in d30e58689. Its pool-held specifications are in
   `Compze.Tests.Integration/WithEveryThreadPoolThreadHeld/The_remotable_typermedia_navigator_calling_its_own_endpoint.cs`.
5. **The outbox's synchronous save,** in all four SQL layers, with PostgreSQL's insert split for both paths. *Done:
   3f0d0277d.*
6. **`Publish` publishes exactly-once tevents,** exactly-once tevent handlers get their synchronous form,
   `TaggregateUnitOfWork.Dispatch` loses the bridge, and the sample's two handlers become synchronous. Items 5 and 6
   complete topic `1072e44eed7d471b9258b1dda96f180d`. *Done: 1a9ef6ace.*
7. **The inbox's synchronous admission of a tommand sent to itself,** in all four SQL layers. *Done: 37e79310c.*
8. **`Send`,** with its three paths, and the synchronous form of the exactly-once tommand handler. *Done: 3f648275a,*
   with one specification fixed after it (804935c44): the experiment's taggregate tevent handler, registered
   asynchronously, which a taggregate's publish now refuses.
9. **The documentation:** the interfaces', compze.net's pages, `dev_docs/tessaging.md` and
   `dev_docs/tevent-delivery-model.md`, and the backlog document; and the changelogs. *Done: 63e1740c4.* The pages are
   Tessaging in one process, Typermedia in one process and navigating, the delivery guarantees, and the taggregate
   stores.
