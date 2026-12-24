# Changelog

All notable changes to Compze.Tessaging will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/).

## 0.116.0-alpha

- **The package Compze.Tessaging.Testing is gone:** Compze.Serialization.Testing replaces it. It lists a tessage with `Sample(tessage)`. Its last release is 0.115.0-alpha. The
  [changelog of Compze.Serialization.Testing](https://github.com/mlidbom/Compze.Infrastructure/blob/main/src/Compze.Serialization.Testing/CHANGELOG.md)
  says how to upgrade. The samples you have stored still read back.
- **Requires Compze.Internals.Serialization 0.116.0-alpha (was 0.81.0-alpha).** Raise the two together where you pin both: a mix fails.
- **An exactly-once endpoint can declare the same endpoint in both `RequiredPeers` and `UnqueuedPeers`,** and with both
  `EndpointBuilder.RequirePeers` and `EndpointBuilder.DoNotQueueTeventsFor`, in either order. Until now that failed as the endpoint was built.
  - **What it means:** exactly-once tevents are held for that endpoint until it is discovered, as for any required one. Best-effort
    tevents are neither held nor queued for it. They reach it only while it is connected.
  - **When to use it:** for an endpoint that must get every exactly-once tevent, but reads the current state of the rest when it
    returns. Without the second declaration, best-effort tevents queue up in memory for as long as it is away, and at 10,000 of them publishing fails.
  - **A best-effort endpoint still can't declare both.** It publishes no exactly-once tevents, so nothing would be held for the other endpoint. The
    error now says what to do.

## 0.115.0-alpha

- **`RequiredPeers`, and `EndpointBuilder.RequirePeers`, hold exactly-once tevents too.** Until now they held only best-effort
  tevents. An exactly-once tevent published before a subscriber was first discovered wasn't stored for it, required or not, so
  that subscriber never got it. Now, each time an exactly-once endpoint starts, it stores every exactly-once tevent it
  publishes for each endpoint it requires, until it has discovered that endpoint. Then it delivers those that the endpoint
  subscribes to, in order, and deletes the rest.
  - **What it gives an application:** an endpoint can publish as soon as it has started, whether or not its subscribers are
    there. A subscriber deployed for the first time, or in a version that subscribes to more, gets what was published
    since the publisher started. Code that waited for the first contact with a subscriber before it published can require the subscriber instead.
  - **What decides:** the first discovery of the required endpoint after the publisher's start. When both are
    replaced by new versions, the publisher can discover the subscriber's old version first, and what only the
    new one subscribes to isn't delivered to it. Replace the subscriber first when that matters. The page *Delivery guarantees* says more,
    under *Required endpoints*.
  - **What an endpoint that already requires others notices:** while a required endpoint is away after a restart of the publisher, the outbox
    stores what it otherwise wouldn't. Nothing limits how much, so require only endpoints that will come. The log says at the start how many
    tevents are held for each, and warns at 1,000 and at each tenfold of that.
  - **Existing databases:** there is nothing to do. Each exactly-once endpoint gets two new tables as it starts,
    `«Name»_OutboxHeldTevents` and `«Name»_OutboxHeldTeventTypeClosures`. The other tables, and what the endpoints send each
    other, are unchanged.
  - **Going back to an earlier version** is safe only when nothing is held. An earlier version would deliver held tevents that the endpoint never
    subscribed to, and would stop when it discovers an endpoint that it had never met. So first have the publisher discover the
    endpoints it requires. Or, if what is held may be lost, stop every process of the publisher, and execute this in its domain database, here
    for an endpoint named `Orders`:

    ```sql
    -- What is held, and for which endpoints. Nothing more is needed if this lists none.
    SELECT EndpointId, COUNT(*) AS Tevents FROM Orders_OutboxHeldTevents GROUP BY EndpointId;

    DELETE FROM Orders_OutboxTessageDispatching
    WHERE EXISTS (SELECT 1 FROM Orders_OutboxHeldTevents h
                  WHERE h.EndpointId = Orders_OutboxTessageDispatching.EndpointId
                    AND h.TessageId = Orders_OutboxTessageDispatching.TessageId);
    DELETE FROM Orders_OutboxHeldTevents;
    DELETE FROM Orders_OutboxTessages
    WHERE NOT EXISTS (SELECT 1 FROM Orders_OutboxTessageDispatching d WHERE d.TessageId = Orders_OutboxTessages.TessageId);
    ```
- **The error of an endpoint that can't start without a deleted tessage type says how many of the tevents are held** for an endpoint
  that is required and not discovered yet, which may not subscribe to them. The SQL it gives deletes those too.

## 0.114.0-alpha

- **Requires Compze.Internals.Contracts 0.9.0 instead of Compze.Contracts, which it replaces.** It is for Compze's internal use. If
  your code uses Compze.Contracts and got it only through this package, reference Compze.Contracts 0.8.0 yourself. The two work
  side by side.
- **A failed assertion throws an exception of another type, with the same .NET base type:** the `StateAssertionFailedException` or
  `ArgumentAssertionFailedException` of `Compze.Internals.Contracts.Exceptions`, where it threw the one of
  `Compze.Contracts.Exceptions`. A specification that names the first should name `InvalidOperationException`, and one that names
  the second `ArgumentException`, which works before and after the upgrade. Unchanged, it compiles while another package still
  brings in Compze.Contracts, and fails. A `catch` that names one of them catches nothing.
- **The type name of such an exception changes too, where this package tells you a handler's failure:** in
  `TessageHandlerFailedException.OriginalExceptionType`, in `HandlingFailure.ExceptionType`, and in the inbox's column `ExceptionType`.
  Failures stored before the upgrade keep the old name. The names are for showing and logging, and Compze compares them with nothing.
- **Requires Compze.Infrastructure's packages at the versions that are built on Compze.Internals.Contracts,** the only change in
  them. Raise those that you pin together with Compze's:
  - Compze.Abstractions 0.111.0-alpha (was 0.110.0-alpha)
  - Compze.Internals.Logging 0.77.0-alpha (was 0.76.0-alpha)
  - Compze.Internals.Serialization 0.81.0-alpha (was 0.80.0-alpha)
  - Compze.Internals.SystemBX 0.111.0-alpha (was 0.110.0-alpha)
  - Compze.Internals.TransactionsBX 0.80.0-alpha (was 0.79.0-alpha)
  - Compze.Internals.UnitOfWork 0.82.0-alpha (was 0.81.0-alpha)
  - Compze.UnitOfWork 0.82.0-alpha (was 0.81.0-alpha)

## 0.113.0-alpha

- **A tuery no longer fails when its connection is lost.** It concerns a tuery from one endpoint to another that is on its way, or
  being executed, when the other endpoint's process stops, is killed or can't be reached any more. Until now, the call failed
  with a `TessageOutcomeUnknownException`. The calling endpoint now asks again, since a tuery only reads: the same process if it is
  still there, and otherwise the endpoint's next process, for which it waits within the handler-availability timeout.
- **A tuery's handler can therefore run twice for one call,** and the first run may still be going when the second begins. So it must
  only read. If a tuery's handler changes something, make the tuery a tommand.
- **What this changes for code that calls another endpoint:**
  - A tuery is asked again only once for each call, and only for a lost connection. A handler's failure, a deadline that expires, a
    cancellation, and an unknown outcome that the other endpoint itself reports end the call as before.
  - If the connection is lost a second time, or no next process comes in time, the call fails with a
    `TessageOutcomeUnknownException`, as before. In the second case, that is up to 30 seconds later than before, unless the
    handler-availability timeout is declared otherwise, and its `InnerException` is the `NoHandlerForTypermediaTypeException` that says
    which endpoint is down.
  - A typermedia tommand is never sent again once it may have been executed: its caller gets the `TessageOutcomeUnknownException` at
    once, as before.
  - `TypermediaClient` is unchanged. It connects to the addresses it is given, and asks nothing again.

## 0.112.0-alpha

- **A call no longer fails when it meets another endpoint in the middle of a restart.** A tuery or typermedia tommand from one
  endpoint to another already waited, within the handler-availability timeout, when no endpoint that handles it was connected.
  It now waits for the endpoint's next process in these two cases too, and is then sent again. In both it certainly wasn't
  executed:
  - **The other endpoint rejected the call because it was stopping.** Until now, the call failed at once, with an
    `EndpointStoppingBeforeExecutionException`.
  - **The other endpoint's process was gone, and the calling endpoint hadn't noticed yet,** such as in the first second after
    a crash. Until now, the call failed at once, with a `TessageNotExecutedException`.
- **What this changes for code that calls another endpoint:**
  - A call to an endpoint that stops or crashes for good fails only when the handler-availability timeout expires, 30 seconds
    unless declared otherwise, with a `NoHandlerForTypermediaTypeException`. That was already so for a call made a second later.
  - Code that catches `EndpointStoppingBeforeExecutionException` to make the call again is no longer needed where one endpoint
    calls another. Such a call gets it only when its own endpoint is stopping too.
  - `TypermediaClient` is unchanged. It connects to the addresses it is given, and waits for nothing.
  - A call that is cut off after it was sent still fails with a `TessageOutcomeUnknownException`, and is never sent again.
- **Fixed: a handler that waited for another endpoint held up its own endpoint's stop,** for up to the handler-availability
  timeout. A tuery handler or a typermedia tommand handler that sent something no known or connected endpoint handles went on
  waiting for one while its endpoint stopped, and the stop waited for the handler. Now such a call or send fails at once when
  the stop begins, as the documentation says: with a `NoHandlerForTypermediaTypeException` or
  `MultipleHandlersForTypermediaTypeException`, and an exactly-once tommand with a `NoHandlerForTessageTypeException`. So a
  handler that runs while its endpoint stops no longer finds an endpoint that connects only then. One that is connected already,
  it can still call. `IEndpoint.AwaitReadinessAsync` also throws as soon as the stop begins.
- **Fixed: an endpoint's stop could fail when a subscription notification handler failed just as the stop cancelled it.** If a
  handler registered with `IBestEffortSubscriptionNotifications.OnDeliveryStartedOrResumedFrom` ended with an exception other
  than the cancellation, stopping or disposing the endpoint threw it. It is now logged, and the endpoint's next start runs the
  handler again.
- **Fixed: two endpoints could receive two of the same exactly-once tevents in opposite orders.** It could happen when more than
  500 deliveries waited to be sent at once, while another unit of work that had published to both endpoints was just
  committing. The two tevents came from units of work that committed at about the same time, which may come in either order,
  but in the same order to every endpoint. Each endpoint still received every tevent once.
- **Fixed: once an endpoint had stranded a tessage, its outbox stored everything it delivered to the same receiver
  afterwards, for good.** An endpoint strands an exactly-once tessage when the endpoint it is for comes back no longer
  handling the tessage's type, or no longer subscribing to it. Nothing was lost or delivered twice, but the outbox's tables
  grew. Now only the stranded tessages themselves stay stored.
  - **What has piled up is deleted without anything to do:** up to 500 tessages a second for each receiver, from the next
    tessage it acknowledges on.

## 0.111.0-alpha

- **Upgrade all of an application's processes together: this version changes what they send each other.** The transport's
  protocol is at version 7, so a process with this version and one with 0.110.0-alpha or earlier can't call each other. A
  call between them fails with a `TessageNotExecutedException` whose `InnerException` is a
  `ProtocolVersionMismatchException`. A pipe's name now begins `Compze.v7.`. What is stored is unchanged.
- **`TessageHandlerFailedException` gives the type and the message of the exception that failed the call.** Both used to
  exist only inside the exception's own long message, so an application couldn't show the handler's message alone. The
  long message is unchanged.
  - **`OriginalExceptionMessage`** is the message of the exception that the handler threw.
  - **`OriginalExceptionType`** is the full .NET name of that exception's type, for showing and logging only. Code that
    makes decisions by it breaks when the exception is renamed.
  - If the handler returned a result that can't be serialized, they give the message and the type of the exception that
    the serialization failed with.

## 0.110.0-alpha

- **Requires Compze.Abstractions and Compze.Internals.SystemBX 0.110.0-alpha, which Compze.Infrastructure releases from now
  on,** with their package ids, namespaces and code unchanged. Their versions no longer follow Compze's: an application that
  pins them, as in a Directory.Packages.props, takes the versions Compze.Infrastructure releases, 0.110.0-alpha at the
  least. Raise them together with Compze's packages this time, since those of 0.109.0-alpha and earlier require them at
  exactly their own version.

## 0.109.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.108.0-alpha

- **No longer depends on Microsoft.Extensions.Caching.Memory,** which it didn't use. Code that got that package only through this one
  must reference it itself.
- **Tessaging no longer rejects a taggregate's tevent.** `IUnitOfWorkTeventPublisher` and `IIndependentTeventPublisher` threw an
  `ArgumentException` for one, as did `TommandHandlerResult`. They now publish or schedule it like any other tevent, and its
  subscribers are told of a change that no taggregate made. Compze.Teventive's build warning CompzeTeventive0007 (a taggregate's tevent
  is published from outside the taggregate) still warns of it, except of a tevent held as an `ITevent`, or in code built without the
  analyzer.

## 0.107.0-alpha

- **Fixed: an endpoint started inside a `TransactionScope` that suppresses the transaction could stop on a fatal failure,** "The
  current TransactionScope is already complete", once the scope had ended. Everything the start set going belonged to the scope,
  the endpoint's handlers included. A start now leaves the caller's scope behind.
- **An endpoint's start now runs on the thread pool from the beginning.** It used to run on the thread that called
  `IEndpoint.StartAsync` until it first had to wait. So what you implement and the start calls, such as an
  `IEndpointAddressAnnouncer` or an `IEndpointRegistry`, could be called on that thread, and never is now. This matters if yours
  relies on being on it, such as a UI thread.
- **The callbacks of `IBestEffortSubscriptionNotifications.OnDeliveryStartedOrResumedFrom` and
  `ExactlyOnceEndpointBuilder.OnHandoverRequested` see the `AsyncLocal<T>` values of the code that built or started the endpoint
  again,** as before 0.106.0-alpha. In that version, a test framework that finds the current test through such a value, as xUnit
  does, lost what those callbacks logged. They still run inside no `TransactionScope`.
- **Fixed: a tuery or a typermedia tommand sent to another endpoint while its own endpoint was stopping got the exception
  "router is stopped".** It concerned work outside transactions that the stop waits for, mostly tevent observers. An observer's
  failure isn't retried, so what it was doing was never done. Now:
  - **When the endpoint that handles it was connected as the stop ended the discovery of other endpoints,** the call goes
    through, and the stop waits for its result, within its 30 seconds. If the other endpoint has stopped too, the call fails at once.
  - **Otherwise,** the call throws `NoHandlerForTypermediaTypeException` at once, or `MultipleHandlersForTypermediaTypeException` when
    several connected endpoints handle it. The message says that the endpoint was stopping. A call that was already waiting for a
    handler fails the same way.
  - **Once the endpoint has stopped,** a call throws an `InvalidOperationException`, as before. Its message now says so.
- The messages of `NoHandlerForTessageTypeException`, `NoHandlerForTypermediaTypeException` and
  `MultipleHandlersForTypermediaTypeException` are worded differently. They still say what was missing, how long the send waited, and
  which endpoints are known.

## 0.106.0-alpha

- **Fixed: a handler that sent a tommand to another endpoint while its own endpoint was stopping got the exception "router is
  stopped".** A stopping endpoint first closes its connections, and then finishes handling the tessages it has begun with. A
  handler that sent a tommand meanwhile failed, though the tommand only had to be stored. The tommand it was handling could
  be marked failed for it, and when what a nontransactional handler returned led to the send, the endpoint stopped on a fatal
  failure, and did the handler's work outside the database again at its next start. Now:
  - **When the endpoint knows which endpoint handles the tommand,** the send succeeds. The tommand is stored, and delivered at
    the endpoint's next start, once and in order. The next start may be that of another process that took the endpoint over.
  - **When it knows none,** the send throws `NoHandlerForTessageTypeException` at once, as it does while the endpoint runs, but
    without waiting any longer, since the endpoint can't discover one any more. The message says that the endpoint was stopping.
    What follows is the same as while it runs.
  - An endpoint that is stopped before it has discovered the endpoints it sends to can still fail in that second way. Its
    start completes before it necessarily has: await `IEndpoint.AwaitReadinessAsync` before you stop it, as in a test
    whose endpoints begin with empty databases.
    [Sending while the endpoint stops](https://compze.net/Compze/Tessaging/_docs/readiness-and-waiting-sends.html#sending-while-the-endpoint-stops)
- **Starting an endpoint inside a transaction now throws an `InvalidOperationException`,** before anything has started: starting
  an endpoint can't take part in a transaction, since a rollback couldn't undo it. The start went ahead before, or failed
  partway, and an endpoint whose start fails partway can't be started again.
  - An application that starts an endpoint while a transaction is ambient gets the exception with this version: in a unit of
    work, or in a `TransactionScope` of its own. Start the endpoint before the transaction begins, or after it has ended.
  - The rejected start leaves the endpoint as it was, so the same endpoint can then be started outside the transaction.
- **Fixed: work that a callback of an endpoint started and left running could fail once the endpoint stopped,** with the
  `InvalidOperationException` "The current TransactionScope is already complete". It failed wherever it began a unit of work
  or read the ambient transaction. This concerned:
  - the handlers registered with `IBestEffortSubscriptionNotifications.OnDeliveryStartedOrResumedFrom`, such as one that starts
    a monitor. The monitor's next read of a store could fail once the endpoint had stopped, before it was disposed;
  - the work declared with `ExactlyOnceEndpointBuilder.OnHandoverRequested`.

  Compze ran both inside a `TransactionScope` of its own, which whatever they started inherited. They now run inside none.
  They no longer see the `AsyncLocal<T>` values of the code that built or started the endpoint either.

## 0.105.0-alpha

- **A container with a `LocalTessagingEngine` and no endpoint now checks too that it can supply what its handlers and
  observers take as parameters,** as building an endpoint has since 0.103.0-alpha. Without the check, a handler that takes a
  component nobody registered failed only when it ran.
  - The check runs the first time the engine is used: when anything in the container publishes a tevent, navigates, creates a
    dynamic observer or resolves the `ILocalTessagingEngine`, whichever handler that concerns. If something is missing, that
    fails, and so does each later use.
  - The error names every such handler, and the path from each component it takes to what nobody registered.
  - An application with such a handler that never ran works today, and doesn't with this version. Register what is missing,
    or don't register the handler.
  - A test that declares all of an application's handlers, but registers only some of its components, can turn the check
    off: `AllowHandlersWithMissingDependencies()`, in Compze.Tessaging.Hosting.Testing, now works on the engine's builder too.
- **An exactly-once endpoint doesn't start while it still has to send a tessage whose type is gone from its code,** deleted or
  without its type mapping. It used to start, and then stopped itself once it came to that tessage: at once, or weeks later,
  when the endpoint the tessage was for ran again. The same goes for a scheduled tevent whose type is gone, which failed when
  it came due.
  - **An application that starts today may not start with this version.** That takes a tessage of a type you have deleted, which
    still waits in an endpoint's outbox or among its scheduled tevents, perhaps for an endpoint that is gone for good. Before
    you upgrade, look for such tessages with the queries in
    [Deleting a tessage type](https://compze.net/Compze/Tessaging/_docs/administration.html#deleting-a-tessage-type).
  - The error names each type, says how many tessages wait and for which endpoints, and what you can do: go back to the
    earlier version and let it send them, put the type back, or delete them, with the SQL that the error gives. For a tevent
    scheduled before you upgrade, it can have the type's id in place of the name.
  - The endpoint sends and handles nothing before the check, so the earlier version can go on where it was. If the new
    process took the endpoint over from the earlier version's, that one has stopped: start it again.
  - The error also covers the received tessages that the endpoint hasn't handled yet, for whose types it already refused to start.
    It now names all that is missing at once.
  - A tessage marked failed doesn't prevent the start, nor does one that the endpoint has already given up sending, since its
    receiver came back no longer handling its type.
- **An endpoint goes on sending when a tessage that its receiver already has is missing from its outbox,** since someone deleted
  it. It used to stop itself at the next tessage for that receiver, at every start. It now logs a warning, and sends what
  follows. Each tessage still arrives once, and in order. This concerned:
  - tessages that were delivered. The error of a
    [migration of a domain database](https://compze.net/docs/serialized-data/migrating-a-domain-database.html) suggests deleting
    those whose type is no longer mapped, and that could stop the endpoint;
  - tessages that the receiver had got, while the connection broke before it could confirm that.

## 0.104.0-alpha

- **Fixed: a failed tessage could stop its endpoint once the tessage's type was gone from the code,** deleted or without
  its type mapping. An endpoint that observes `ITessageMarkedFailed` stopped itself right after each start. One that
  doesn't ran, but listing its failed tessages threw, for those of every other type too. Now:
  - Such a tessage is listed, and reported after each start, under the last name its type had:
    `FailedTessageResource.TessageTypeName` and `ITessageMarkedFailed.TessageTypeName`. Observers get it untyped, and
    typed reads such as `EndpointAdministration.FailedTessagesOf<TTessage>()` skip it.
  - Its `FailedTessageResource.Retry` is null, since nothing could handle it. Posting a retry taken while the endpoint had
    the type throws an `InvalidOperationException`, and leaves the tessage marked failed.
  - Once the endpoint has the type again, the tessage can be retried as any other.
  - You no longer need to delete such tessages from the inbox table before you delete their type.
  - An endpoint still refuses to start while its inbox holds a tessage of such a type that it hasn't handled yet. The error
    names the type.
- **`FailedTessageResource.Retry` is also null for a failed tevent whose own type has gone since it was marked failed, while
  its publisher wrapper's type has not.** It had a retry, which could only fail again.
- Requires Compze.SerializedData 0.4.0-alpha (was 0.3.0-alpha), whose `ISerializedDataMigrator` fails when the database records the
  version of an assembly that the migration's container doesn't map.

## 0.103.0-alpha

- **Building an endpoint fails when its container can't supply what a handler or an observer takes as parameters.** Such an
  endpoint started before, and the handler then failed every time it ran: an exactly-once tommand was retried for 5
  minutes, blocking those behind it, and then marked failed.
  - The error names every such handler, and the path from each component it takes to what nobody registered.
  - Only what handlers need is checked. A registered component that no handler depends on may lack anything.
  - An application with such a handler that never ran starts today, and doesn't with this version. Register what is
    missing, or don't register the handler.
  - What a handler resolves itself, such as with `unitOfWork.Resolve<T>()`, isn't checked.
  - A test that builds a large endpoint with only the components it needs can turn the check off:
    `EndpointBuilder.AllowHandlersWithMissingDependencies()`, in Compze.Tessaging.Hosting.Testing.
- **A handler that runs in a unit of work can take its `IUnitOfWorkResolver` beside its components,** at any position among
  them. That compiled before, but failed each time the handler ran, because the container can't supply a unit of work.
- **Requires Compze.DependencyInjection 0.74.0-alpha,** whose `IDependencyInjectionContainer.FindMissingServices` the
  check uses.

## 0.102.0-alpha

- **Fixed: what an endpoint waited for on a `FakeTimeProvider` could come late or never, if a test advanced the clock just as
  the endpoint set its timer.** The endpoint read the clock, the test advanced it, and the timer then counted from the
  advanced time. Since a fake clock doesn't go on by itself, a test that had advanced it far enough waited in vain, now and
  then. Each of these now comes when the clock reaches its time, to the tick:
  - a tevent scheduled with `PublishAtAsync` or `PublishAt`
  - the retry of a tessage whose handling failed. Its delay now counts from the failure, so a test can advance the clock as
    soon as it observes `ITessageHandlingAttemptFailed`.
  - the `HandlingAttemptTimeout` of a non-transactional tommand handler
  - the deadline of a remote typermedia call
- **Fixed: an endpoint could lose a scheduled tevent until its next start, if a `FakeTimeProvider` ran the endpoint's timer on
  the thread that was setting it.** That happened when the clock was advanced in the moment after the timer was set.

## 0.101.0-alpha

- **Fixed: a tuery or a typermedia tommand navigated as one that returns a base type of its declared result returns the
  declared result, whole.** `IRemotableTuery<TResult>` and `IRemotableTypermediaTommand<TResult>` are covariant, so a tuery
  that declares a `Car` can be passed to `IRemotableTypermediaNavigator` as an `IRemotableTuery<Vehicle>`. The navigator
  read its result as a `Vehicle`: a base class with instances of its own came back without the members of `Car` and with
  no error, and an abstract class, an interface or `object` threw. A list navigated as a list of a base class did the
  same. Only the caller needs this version: what an endpoint sends is unchanged.

## 0.100.0-alpha

- **`IRemotableTypermediaNavigator` sends an `IEndpointAddressedTypermediaTessage` to the endpoint it is addressed to,**
  however many endpoints serve its type, the navigating endpoint included. `TypermediaClient`'s navigator does too, so one
  client can be connected to several endpoints that serve the same API. Every other tuery and typermedia tommand is routed
  by its type, as before.
  - If the endpoint isn't connected, the call waits within the handler-availability timeout and then fails with a
    `NoHandlerForTypermediaTypeException` that names it. A `TypermediaClient` fails at once.
  - An endpoint rejects a tuery or tommand addressed to another endpoint before any handler runs.
  - `AwaitReadinessAsync` counts such a type as reachable when at least one connected endpoint serves it.
- **Breaking: `Administration.FailedTessage` is `FailedTessageResource`, and so is `FailedTessage<TTessage>`.** The types of
  a tapi are named for their kind: `...Resource` or `...Page`, `...Tuery` and `...Tommand`. Code that names the type
  renames it. Code that takes it from a page with `var` compiles unchanged.

## 0.99.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.98.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.97.0-alpha

- **Requires Compze.Threading 0.32.1 and the packages built on 0.32. Raise them all in one move.** Compze.Threading 0.32.0
  was a binary break: a package built on 0.31 fails at run time on 0.32 wherever it awaits through `caf()`, and NuGet
  doesn't warn of it. The set: Compze.Threading.Interprocess 0.33.2-alpha, Compze.DependencyInjection 0.73.0-alpha, the
  Compze.Internals.Sql packages 0.83.0-alpha, Compze.UnitOfWork 0.81.0-alpha, Compze.SerializedData 0.3.0-alpha,
  Compze.Internals.Logging 0.76.0-alpha and Compze.Internals.TransactionsBX 0.79.0-alpha, and in tests Compze.Must 0.21.0,
  Compze.Threading.Testing 0.30.0-alpha and Compze.DbPool 0.42.0-alpha with its service tool.
  Code that names what these renamed renames it:
  - Compze.Threading: `IProcessLock.FindLastHolderDescription()`, `IProcessLockFamily.CreateLock(lockName)`, `NewGlobal` and
    `NewLocal` on `IMutex`, `IAwaitableMutex`, `IProcessShared` and `IAwaitableProcessShared`, `LockTimeoutException`,
    `ConditionWaitTimeoutException`, `TestingTaskRunner.Create(timeout)`, and `IAwaitableMonitor.New()` for the removed
    `WithDefaultTimeout()`.
  - Compze.DependencyInjection: its four classes of extension members end in `MI` where they ended in `CE`.
  - Compze.DbPool: `IDbPool.GetDatabase`, `IReservedDatabase.ShareReservation` and `ShareReservationAsync`, and the pool
    factories `IDbPool.NewMsSql()`, `NewPgSql()` and `NewMySql()`.
  See the [Compze.Threading changelog](https://github.com/mlidbom/Compze.Threading/blob/Compze.Threading/v0.32.1/src/Compze.Threading/CHANGELOG.md#0320).

## 0.96.0-alpha

- **Breaking change for compiled consumers: the classes that hold the registrars' extension members end in `MI`, for
  mixin, where they ended in `CE`.** Rebuild against this version. Code that calls `ForTommand`, `ForTevent` and `ForTuery`
  as members needs no change. The nine are `IBestEffortTeventHandlerRegistrarMI`, `IDeferredTommandHandlerRegistrarMI`,
  `IExactlyOnceTeventHandlerRegistrarMI`, `IExactlyOnceTommandHandlerRegistrarMI`,
  `INonTransactionalAtLeastOnceTommandHandlerRegistrarMI`, `INonTransactionalTypermediaTommandHandlerRegistrarMI`,
  `ITeventObservationRegistrarMI`, `ITueryHandlerRegistrarMI` and `ITypermediaTommandHandlerRegistrarMI`.
  `NavigationSpecificationTessageExtensions` is `NavigationSpecificationTessageMI`.
- **Requires Compze.Internals.Serialization at 0.80.0-alpha and Compze.SerializedData at 0.2.0-alpha, breaking releases
  of theirs.** Raise them together with Compze and the Compze.Internals.Sql packages at 0.82.0-alpha.
  Code that reads stored JSON directly renames its calls: `IStoredJson.DescribeLosses`, `IStoredJson.GetStoredMembers` and
  `IStoredJson.For`, the named argument `isNoneType`, `StoredMember.HasValue` and `StoredMember.FullName`,
  `SerializedDataVersions.GetVersion`, and `SourceVersions` and `TargetVersions` on `SerializedDataMigrationResult`.
  The stored JSON's format is unchanged.
  See the [Compze.Internals.Serialization changelog](https://github.com/mlidbom/Compze.Infrastructure/blob/Compze.Internals.Serialization/v0.80.0-alpha/src/Compze.Internals.Serialization/CHANGELOG.md#0800-alpha).
- **Requires Compze.UnitOfWork and Compze.Internals.UnitOfWork at 0.80.0-alpha.** The public API of Compze.UnitOfWork is
  unchanged. Code that calls the participation extensions of Compze.Internals.UnitOfWork renames its calls:
  `IUnitOfWorkResolver.JoinAmbientTransaction`, `IUnitOfWorkResolver.FindManaging`, `UnitOfWorkId.Current`, which is a
  property now, and `UnitOfWorkId.TryReportPostCommitFailure`.
  See the [Compze.Internals.UnitOfWork changelog](https://github.com/mlidbom/Compze.Infrastructure/blob/Compze.Internals.UnitOfWork/v0.80.0-alpha/src/Compze.Internals.UnitOfWork/CHANGELOG.md#0800-alpha).

## 0.95.0-alpha

- **Requires Compze.TypeIdentifiers at 0.73.0-alpha, a breaking release of its.** An assembly that declares its type
  mapper exhaustive writes `IsExhaustive = true` where it wrote `MapsEveryTypeThatCanBeAValue = true`:
  `[assembly: AssemblyTypeMapper(typeof(TheMapper), IsExhaustive = true)]`. The analyzer and its code fix check the same
  types as before. Stored type ids are unchanged.
  See the [Compze.TypeIdentifiers changelog](https://github.com/mlidbom/Compze.TypeIdentifiers/blob/Compze.TypeIdentifiers/v0.73.0-alpha/src/Compze.TypeIdentifiers/CHANGELOG.md#0730-alpha).

## 0.94.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.93.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.92.0-alpha

- **Breaking change. Compze now requires Compze.DependencyInjection 0.72.0-alpha.** Rebuild consumers against the new
  version. `ContainerBuilder.Build`, `MicrosoftContainerBuilder.Build` and `AutofacContainerBuilder.Build` return
  `IDependencyInjectionContainer`. Code that named `MicrosoftContainer`, `AutofacContainer` or
  `DependencyInjectionContainer`, which are internal now, names `IDependencyInjectionContainer` instead. Code that named
  `ServiceResolver` or `ScopeResolver` depends on `IServiceResolver` or `IScopeResolver`. The interfaces
  `IMicrosoftBuilderInternals`, `IMicrosoftContainerInternals`, `IAutofacBuilderInternals` and
  `IAutofacContainerInternals` are gone.
  See the [Compze.DependencyInjection changelog](https://github.com/mlidbom/Compze.DependencyInjection/blob/Compze.DependencyInjection/v0.72.0-alpha/src/Compze.DependencyInjection/CHANGELOG.md#0720-alpha).
- Registration errors now explain when the handler map closes and why a tuery or tommand type
  can have only one registered handler.
- Transport diagnostics now use `TransportOutcome.RejectedBeforeExecution` and
  `TransportOutcome.RejectedAwaitingPredecessor`. The wire values remain 5 and 7 respectively.
- When discovery skips endpoints running an incompatible protocol, the missing-handler error now
  identifies the endpoints whose advertisements could not be retrieved. The deadlock warning
  describes the handler retry explicitly.
- **Breaking change. Upgrade Compze.UnitOfWork and Compze.Internals.UnitOfWork together to 0.79.0-alpha.**
  Replace `container.ExecuteUnitOfWork(...)` with `container.ScopeFactory.ExecuteUnitOfWork(...)` and recompile.
  Asynchronous calls already use the scope factory. See the
  [Compze.UnitOfWork changelog](https://github.com/mlidbom/Compze.Infrastructure/blob/Compze.UnitOfWork/v0.79.0-alpha/src/Compze.UnitOfWork/CHANGELOG.md#0790-alpha).

## 0.91.0-alpha

- The error for conflicting peer declarations now identifies both `EndpointBuilder.RequirePeers` and
  `EndpointBuilder.DoNotQueueTeventsFor` and explains why required peers need tevents queued until discovery.
- **Breaking change. Compze now requires Compze.DependencyInjection 0.71.0-alpha.** Rebuild consumers against the new
  version. Resolve components and sets through `container.RootResolver` or `scope.Resolver`. Use
  `container.ScopeFactory.BeginScope()` and `container.ScopeFactory.ExecuteInIsolatedScope(...)` to start scopes.
  Pass the corresponding property wherever code expects `Abstractions.IRootResolver` or `Abstractions.IScopeFactory`.
  See the [Compze.DependencyInjection changelog](https://github.com/mlidbom/Compze.DependencyInjection/blob/Compze.DependencyInjection/v0.71.0-alpha/src/Compze.DependencyInjection/CHANGELOG.md#0710-alpha).
- Inbox rejection diagnostics now identify `Inbox.TessageRejectedAwaitingPredecessorException` or
  `Inbox.TessageRejectedAfterFailedRegistrationException`. Delivery outcomes and retry behavior are unchanged.

## 0.90.0-alpha

- **Renamed for standard terms, with no change in behavior.** Replace each sname on the left with the one on the right:
  - `EndpointBuilder.TransportProtocol` → `ConfigureTransport`, and its parameter `registerProtocol` → `registerTransport`
  - `EndpointBuilder.HandlerAvailabilityTimeout(timeout)`, the method → `SetHandlerAvailabilityTimeout`. The property
    `EndpointDeclaration.HandlerAvailabilityTimeout` keeps its sname.
  - `ExactlyOnceEndpointBuilder.RetryPolicy(policy)`, the method → `UseRetryPolicy`
  - `EndpointDeclaration.PeersNotQueuedFor` → `UnqueuedPeers`
  - `ReadinessTypes.These` → `From`, `ReadinessTypes.InAssemblyContaining` → `FromAssemblyContaining`, and
    `ReadinessTypes.InNamespaceOf` → `FromNamespaceOf`, with its parameter `levelsToWalkUpBeforeRecursingDown` →
    `ancestorLevels`
  - `HandlerRegistration.TessageHandlerRoster` → `TessageHandlerMap`
  - `ITommandHandlingAttempt.RecordAtOnce` → `CommitRecord`, and `RecordAtOnceAsync` → `CommitRecordAsync`
  - `FailingTime`, on `IFailedTommandHandlingAttempt`, `FailedTessage`, `ITessageMarkedFailed` and
    `ITessageHandlingAttemptFailed` → `FailingDuration`
  - `TommandExecutionPolicy.CancelHandlingAttemptAfter` → `HandlingAttemptTimeout`
  - `IRetryPolicy<TTommand>.AfterFailure` → `Decide`
  - The parameter `maxTimeToRetry` of `RetryPolicy.GiveUpAfter` → `maxRetryDuration`
  - `Administration.IAdministrationTeventsMayHaveBeenMissed` → `IAdministrationTeventsDropped`, and its
    `ReadFailedTessagesFrom` → `EarliestDroppedAt`
  - `ITessagingAdministration.ThisEndpoint` → `Navigator`
  - `HandlingOrder.AsAdmitted` → `Ordered`, and `HandlingOrder.None` → `Unordered`
  - `ExactlyOnceEndpointBuilder.PartitionTheHandlingOrderBy` → `PartitionHandlingOrderBy`, and its parameter
    `orderingPartitionOf` → `partitioner`
  - `ITeventObservationRegistrar.ForTeventsOfEachUnitOfWork` → `ForTeventsPerUnitOfWork`
  - `Typermedia.EndpointSpeaksAnotherProtocolVersionException` → `ProtocolVersionMismatchException`, its
    `TheEndpointSpeaks` → `EndpointProtocolVersion`, and its `ThisProcessSpeaks` → `LocalProtocolVersion`
  - `OrderingPartitionId.Named` → `FromName`
  - The parameter `listenOn` of `TcpEndpointTransportRegistrar.TcpEndpointTransport` → `listenAddress`
- **The documentation says a tessage is "ordered" or "unordered",** after `HandlingOrder`'s members, where it said that a
  tessage keeps or gives up its place in the handling order, and that a partitioner "returns null for" a tessage, where
  it said "declines". The handler map is no longer called the roster.

## 0.89.0-alpha

- **An at-least-once tommand's failed handling attempts are logged, as a transactional handler's are:** a warning with
  the exception for each failed attempt that is retried, and an error when the retry policy gives up and the tommand is
  marked failed. Only a timeout was logged before.

## 0.88.0-alpha

- **Renamed for standard terms, with no change in behavior.** Replace each sname on the left with the one on the right:
  - `Administration.ITessageTryFailed` and `Administration.ITessageTryFailed<TTessage>` → `ITessageHandlingAttemptFailed`
  - `FailedTries`, on `FailedTessage`, `ITessageMarkedFailed`, `ITessageTryFailed` and `IFailedTommandAttempt` →
    `FailedHandlingAttempts`
  - `AtLeastOnce.ITommandAttempt` → `ITommandHandlingAttempt`
  - `AtLeastOnce.IFailedTommandAttempt` → `IFailedTommandHandlingAttempt`
  - `AtLeastOnce.TommandAttemptId` → `TommandHandlingAttemptId`. Its type id is unchanged.
  - `TommandExecutionPolicy.CancelTryAfter` → `CancelHandlingAttemptAfter`
  - `TommandExecutionPolicy.MaximumConcurrentTries` → `MaximumConcurrentHandlingAttempts`
  - `EndpointBuilder.HandlerAvailabilityPatience` and `EndpointDeclaration.HandlerAvailabilityPatience` →
    `HandlerAvailabilityTimeout`
  - `Exceptions.EndpointNotReadyWithinPatienceException` → `EndpointNotReadyException`
  - `ExactlyOnceEndpointBuilder.KeepTheTommandRunnerLocksIn` → `StoreTommandRunnerLocksIn`
  - `Peers.IPeerMemory` → `IKnownPeers`, and `Peers.RememberedPeer` → `KnownPeer`
  - The parameter `patience` of `IEndpoint.AwaitReadinessAsync` → `timeout`, and the parameter `failedTry` of
    `IRetryPolicy<TTommand>.AfterFailure` → `failedAttempt`
  - `ExactlyOnceEndpointBuilder.HandsOverBetweenProcesses` → `EnableProcessHandover`
  - `ExactlyOnceEndpointBuilder.WhenClaimed` → `OnClaimed`
  - `ExactlyOnceEndpointBuilder.WhenAskedToHandOver` → `OnHandoverRequested`
  - `IEndpoint.HandOverToASuccessorAsync` → `HandOverToSuccessorAsync`
  - The parameter `waitingAtMost` of `ExactlyOnceEndpointBuilder.EnableProcessHandover` → `timeout`, and the parameter
    `successorAnnouncesWithin` of `IEndpoint.HandOverToSuccessorAsync` → `successorAnnouncementTimeout`
- **Exception, log and diagnostic messages say the standard terms,** as the documentation now does: "stores" and
  "persists" for "keeps", "handling attempt" for "try", "rejects" for "refuses", "requests" for "asks", "responds" for
  "answers", "timeout" for "patience", "handover" for "hand-over". A specification that asserts on a message's text
  needs the new words. No behavior changed.

## 0.87.1-alpha

- **An exactly-once endpoint now stops both outbox workers when startup fails or is cancelled before sending begins.**
  Previously, disposing the endpoint could report a background `System.ObjectDisposedException` after the original
  startup failure, for example when another process held the tommand runner lock.

## 0.87.0-alpha

- **Upgrade pinned dependencies with Compze.** Earlier Compze builds can fail at run time with the
  new packages because four members of `TypeIdentifiers.ITypeMap` were renamed and `ITypeMapCE.AssembliesOfItsTypes()`
  was removed. Recompile with Compze.TypeIdentifiers 0.72.0-alpha, Compze.Internals.TypeIdentifiers.Interning 0.73.0-alpha,
  Compze.Internals.Serialization 0.79.0-alpha and the Compze.Internals.Sql and Compze.Sql packages at 0.80.0-alpha.
- **The serializer now honours renames and removals in an assembly in the type map even when its mapper maps
  no types.** It previously rejected those declarations.
- **Check stored data before migrating.** If the database has no recorded version for such an assembly, migration
  reads its data as version 0. Reading newer data as version 0 can silently change values. Verify the source
  version and, if it is newer, record it in the database before migrating.

## 0.86.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.85.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.84.0-alpha

- **The Tessaging SQL layers work in a container that hosts no endpoint,** such as the one an application's migration of
  its serialized data runs in: an exactly-once endpoint now contributes its tables to the domain database's schema only in
  its own container.

## 0.83.0-alpha

- **An exactly-once endpoint's inbox and outbox no longer grow with what it has handled and delivered.** The inbox deletes a
  handled tessage's row in the unit of work that handles it, where it stored it, marked succeeded, before. The outbox deletes,
  in passes a second apart, what a receiver has received, but for the one received tessage of each receiver that the next
  tessage's declared predecessor may be, and stores no rows for a tevent no peer subscribes to. Tessages marked failed and
  stranded tessages are stored as before. Measured with commits that wait for the disk, delivery is as fast as before or
  faster on PostgreSQL and SQL Server, and on MySQL but for two of seven scenarios, which measured up to a fifth slower.
  A database that endpoints used before still stores two kinds of rows they wrote, which nothing reads. With the endpoint
  stopped, delete them, `«Name»` being its tables' prefix, its name: `DELETE FROM «Name»_InboxTessages WHERE Status = 1`,
  and `DELETE FROM «Name»_OutboxTessages WHERE TessageId NOT IN (SELECT TessageId FROM «Name»_OutboxTessageDispatching)`.
  The outbox deletes its other received rows by itself, up to 500 a second, while their receiver acknowledges tessages.

## 0.82.0-alpha

- **Requires Compze.Internals.Serialization 0.78.0-alpha (was 0.77.0-alpha), and Compze.SerializedData 0.1.0-alpha, a new
  dependency:** what an application declares about its serialized data. The serializer of what an endpoint sends, and
  stores in its inbox and outbox, refuses an invalid declaration, made with Compze.SerializedData's attributes, as it
  first serializes the type, with a message that says what to correct, and otherwise serializes as before: the
  declarations take effect only in a migration, which a later release brings.

## 0.81.0-alpha

- **Requires Compze.TypeIdentifiers 0.71.0-alpha (was 0.70.2-alpha), and Compze.Internals.TypeIdentifiers.Interning
  0.72.0-alpha (was 0.71.0-alpha),** where it uses the interner; the interner's SQL backends stay at 0.71.0-alpha. The
  interner requires the core's exact version, so an application that pins Compze.TypeIdentifiers or the interner
  raises the two together.

## 0.80.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.79.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.78.0-alpha

- **Requires Compze.UnitOfWork 0.78.0-alpha, which Compze.Infrastructure releases from now on,** with its package id and
  namespaces unchanged. Its version no longer follows Compze's: an application that pins Compze.UnitOfWork, as in a
  Directory.Packages.props, takes the version Compze.Infrastructure releases, 0.78.0-alpha at the least. Also requires the
  new Compze.Internals.UnitOfWork, through which it takes part in units of work it didn't begin, and
  Compze.Internals.TransactionsBX, which Compze.Internals.SystemBX's helpers for `System.Transactions` moved to.

## 0.77.0-alpha

- Requires Compze.DependencyInjection 0.70.0-alpha (previously 0.69.2-alpha). Upgrade any DI adapters to the same version.
  At shutdown the container reports failures of asynchronous scope cleanup it accepted. If cleanup fails after
  the container stops accepting it, DI rethrows the exception on the thread pool, which normally ends the process.
  Compze.DependencyInjection.ComponentSetExclusivityGuard is now internal.
- Requires Compze.TypeIdentifiers 0.70.2-alpha (previously 0.70.1-alpha), which grants internal access to
  Compze.Internals.TypeIdentifiers.Interning. If you also reference Compze.TypeIdentifiers.Interning directly,
  switch to Compze.Internals.TypeIdentifiers.Interning 0.71.0-alpha in the same upgrade.

## 0.76.0-alpha

- **Breaking: an endpoint and a pure Typermedia client no longer declare a serializer.** They write and read what they
  send and keep with Compze's serializer, with nothing declared. Delete `SystemTextJsonSerializer()` from your endpoints'
  environments and from your pure clients' builds. `EndpointBuilder.Serializer(...)` and
  `TypermediaClientBuilder.ConfigureSerializer(...)` are gone, and so is the reference to Compze.Serialization.SystemTextJson
  that the declaration needed.
- **Breaking: an endpoint or a pure Typermedia client no longer maps Compze.Teventive's types by itself.** Its serializer's
  registration did, which no longer exists. A taggregate store maps them, so an endpoint with one needs nothing more. One
  without, or a pure client, that receives values holding them, such as a resource holding a taggregate's tevents, declares
  them: `RequireMappedTypesFromAssemblyContaining<ITaggregateTevent>()`. Otherwise reading such a value fails with
  "No type mapping found", naming the type id.

## 0.75.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.74.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.73.0-alpha

- **An exactly-once endpoint's start that waits for another process to hand the endpoint over now measures that wait,
  `HandsOverBetweenProcesses(waitingAtMost)`, on its clock,** the `TimeProvider` registered in its container, as its stop
  and its process lock's keepalive do. It still tries for the endpoint's lock every 100 milliseconds in real time. A
  test that registers a `FakeTimeProvider` and doesn't advance it no longer sees such a start give up: it waits until the
  running process lets the endpoint go.

## 0.72.0-alpha

- Disposing a running engine while a prepared write commits could leave its SQL connection open. For a transaction
  begun by a Compze unit of work, the engine now lets cleanup finish before reporting the committed tevent that
  observers can no longer receive. Applications must still call `ILocalTessagingEngine.StopAsync` before disposal.
- Requires Compze.DependencyInjection 0.69.2-alpha, up from 0.69.1-alpha, so a synchronous scope can finish
  after its container closes.
- **An endpoint's stop, and its process lock's keepalive, now pass on the endpoint's clock, the `TimeProvider` registered
  in its container:** the stop's 30-second grace, its 5-second final join once forced, and a hand-over's 2-minute budget,
  as well as the process lock's ping of its database session every 30 seconds. With no clock registered, they pass in real
  time as before. A test that registers a `FakeTimeProvider` brings them on by advancing it, and must advance it for a
  stop that overruns to be forced or to time out.

## 0.71.0-alpha

- **Requires newer patch versions of other Compze packages:** Compze.TypeIdentifiers 0.70.1-alpha (was 0.70.0-alpha), Compze.TypeIdentifiers.DependencyInjection 0.70.1-alpha (was 0.70.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.70.1-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.70.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.69.1-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.69.0-alpha

- **Breaking: disposing a plain container no longer stops its local Tessaging engine.** The application stops it, with
  `ILocalTessagingEngine.StopAsync`, before it disposes the container. Once the container has created the engine,
  disposing the container before the stop has finished throws `System.InvalidOperationException`, whether the disposal
  is synchronous or asynchronous, and drops what the observers had yet to observe, saying how much. The container still
  disposes its other components. In a generic host, stop the engine in a hosted service of your own, whose `StopAsync`
  awaits `ILocalTessagingEngine.StopAsync`: the host stops its hosted services before it disposes the container.

## 0.68.1-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.68.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.67.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.66.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.65.0-alpha

- **Breaking.** Once a plain container has created its local Tessaging engine, synchronous disposal throws
  `System.InvalidOperationException` until the engine has stopped. Nothing is disposed. Await
  `ILocalTessagingEngine.StopAsync` first to dispose synchronous components on the calling thread, or use
  `await using` to let `IAsyncDisposable.DisposeAsync` stop the engine and drain observers before disposal.
- Asynchronous inbox operations now await disposal of their scopes. Replacing a peer connection awaits the old
  sender before starting the replacement, without holding the router's lock.
- A failed endpoint build rethrows the original exception. Cleanup of the partial container can finish in the
  background. A retry can meet a resource the previous build is still releasing.

## 0.64.0-alpha

- **Every Compze package now releases at one version, and requires the Compze packages it depends on at exactly that
  version:** each release publishes all of them. Upgrade them together, all to one version: NuGet refuses a mix of
  versions.

## 0.63.2-alpha

- **A disposal that times out now releases the endpoint's resources automatically once the work ends.** The call still
  throws the timeout. The endpoint disposes its container on the thread pool, then releases its process lock. A later
  `IAsyncDisposable.DisposeAsync` awaits that release and throws any failure, which is also logged. Stopping first
  with `IEndpoint.StopAsync` and disposing after the stop finishes still starts disposal on the caller's thread.

## 0.63.1-alpha

- Fixed best-effort delivery tracking across hosts. A testing host could keep counting a tevent after successful delivery to another host and time out waiting for rest.
- Fixed best-effort handling tracking for tevents from another host. A testing host now counts the incoming tevent until it handles or drops it, preventing premature rest and a `System.Collections.Generic.KeyNotFoundException` on completion.

## 0.63.0-alpha

- **An application can take an ordering partition offline, and bring it back online:** `IOrderingPartitions`, in the
  container of an endpoint that declares an ordering partitioner, with `TakeOffline` and `BringOnline`. The endpoint
  keeps an offline partition's tessages, untried, in their order, and handles the other partitions' meanwhile. A try
  under way runs to its end, and a tessage waiting to be tried again stops waiting. Back online, the partition's
  tessages are handled in their order, behind what the endpoint is about to handle then. The time a tessage is kept
  doesn't count toward its failing time. Compze stores nothing of it: the application takes offline what it holds
  offline as the endpoint starts, in its `WhenClaimed` work.
- **An at-least-once tommand keeps its place in the ordering partition its endpoint's partitioner names for it.** The
  partitioner is asked about the tommands of nontransactional handlers too. One it puts in a partition holds up the
  tessages of its partition that arrive after it, until it is handled or marked failed, its waits between tries
  included. Its tries count against its registration's `MaximumConcurrentTries`, and its waits against nothing. One it
  declines keeps no place, as before.

## 0.62.0-alpha

- **An endpoint can keep its handling order for each key: its ordering partitioner.**
  `ExactlyOnceEndpointBuilder.PartitionTheHandlingOrderBy` declares a function that names the `OrderingPartitionId` of
  each tessage that keeps its place in the handling order, such as the order a tevent concerns, or declines it with
  `null`. The endpoint handles a partition's tessages one at a time, in the order they arrived, and different partitions
  at the same time, up to 20 at once; one that keeps failing holds up only its own partition. A tessage the partitioner
  declines keeps its place among all the others. A partitioner that throws stops the endpoint, on a fatal failure. An
  endpoint that declares no partitioner handles as before.
  - **What it gains, measured on a workstation with commits that wait for the disk:** with a handler that takes 20 ms, a
    receiver handles 390 to 890 tevents of 100 keys a second, by the database, against about 40 one at a time.

## 0.61.0-alpha

- **Remote-call deadlines follow the clock in each container.** For a caller with a custom clock, use
  `RemoteCallDeadline.Seconds(30, clock)`, `Minutes(minutes, clock)` or `new RemoteCallDeadline(duration, clock)`.
  The original overloads use system time. A deadline still starts when created, and every navigation step shares it.
  The wire still carries only the time left. Each receiver counts that time from arrival on its own clock.
- The endpoint clock controls the wait for handlers, readiness, subscription notification attempts and retries, the
  subscriber's hand-over limit and checks for a process requesting a hand-over. It also dates outbox failures and
  endpoint catalog entries. Lock timeouts and safeguards against hanging connections and stops still use real time.
- **Requires newer minor versions of other Compze packages:** Compze.Threading 0.30.0 (was 0.29.0), Compze.Threading.Interprocess 0.30.0-alpha (was 0.29.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Abstractions 0.18.1-alpha (was 0.18.0-alpha), Compze.DependencyInjection 0.25.1-alpha (was 0.25.0-alpha), Compze.Tessaging.Abstractions 0.27.1-alpha (was 0.27.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.60.1-alpha

- **Independent at-least-once tommands can record their results concurrently.** A slow local handler of
  one result could make unrelated journal steps queue with database connections in hand, exhausting
  the pool. Steps now share the lock that prevents a change of runner until they commit.

## 0.60.0-alpha

- **An endpoint can add members to typermedia results and existing tevents.** Clients and subscribers skip
  members they don't know, including on best-effort delivery and when the inbox retries an exactly-once tevent.
  The inbox keeps the original body. Tommands and tueries still refuse unknown members. A new tevent type
  still requires upgrading its subscribers before publishing it.

## 0.59.1-alpha

- **Fewer database round trips for exactly-once delivery.** The receiver admits a batch in one database
  command and the sender marks it received in one update. No change to ordering, the wire or the tables.
  - With ten concurrent publishers, durable commits and `HandlingOrder.None`, a pair handled 3.46 times
    as many tevents per second on SQL Server, 2.65 times as many on PostgreSQL and 1.70 times as many
    on MySQL in our measurements. With `AsAdmitted` the gains were 10%, 5% and less than 1%.
  - The sender can publish fewer tevents per second when both endpoints share a database server.
    Faster delivery competes with publishing for that server. Less work remains queued.
    A lone tevent took about 0.4 to 0.6 ms longer on MySQL.
  - If the database rolls back a numbering round or a mark as a deadlock victim, the sender retries
    the whole operation, logging each retry at Warning. A fifth failed attempt stops the endpoint.

## 0.59.0-alpha

- **Units of work that publish or send exactly-once tessages to the same receiver commit side by side, and no longer
  arrive in exactly the order the database committed them.** Each unit of work held its receivers' delivery streams from
  the moment it wrote its tessages to the end of its commit, the commit's wait for the disk included, so units of work
  that published to one receiver committed one at a time. Now a unit of work writes its tessages with no place in the
  stream, and the sending endpoint gives committed tessages their places afterwards, in the order they were written.
  - **The order a receiver gets:** what one unit of work sends comes in the order it sent it, and what a unit of work sends
    after another has committed comes after what that one sent, as before. Two units of work that commit at the same time,
    so that neither could see the other's work, may come in either order, but in the same order to every receiver they
    both send to. Before, they came in the order the database committed them.
  - **What it gains, measured on a workstation with half-speed cores, tevents handled a second with ten units of work at
    once:** with commits that wait for the disk, 2.5 times as many on MySQL and 1.3 times on PostgreSQL, for a receiver
    that handles them in any order; for one that handles them as admitted, 1.25 times on MySQL and a few percent more on
    PostgreSQL and SQL Server. With one unit of work at a time, as many or up to 16% more.
  - **What it costs:** a tevent published alone reaches its receiver 4 to 6 milliseconds later, the time the sender takes to
    give it its place. Giving places is a transaction of its own, so several endpoints that each publish one at a time,
    with their databases on one server, get 3 to 7% fewer through on PostgreSQL and SQL Server.
  - **Breaking: the outbox's dispatching table changes,** in each database's package: Compze.Tessaging.MicrosoftSql,
    Compze.Tessaging.PostgreSql and Compze.Tessaging.MySql. Their changelogs say how to alter an existing outbox's tables.

## 0.58.0-alpha

- **An endpoint can stop for a successor:** `IEndpoint.HandOverToASuccessorAsync(successorAnnouncesWithin)` stops it
  as `StopAsync` does, for a new instance of it that announces it within that time, as when an application restarts to
  update itself. A registry that can tell of it, Compze.Hosting's `InterprocessEndpointRegistry`, marks the hand-over in
  place of the endpoint's address, so that a process that looks the endpoint up there meanwhile waits for the
  successor rather than find the endpoint gone. A class of your own that implements `IEndpoint` implements the new
  member too.
- **An exactly-once endpoint that hands over between processes marks the hand-over by itself:** asked by its successor,
  it gives the successor its `waitingAtMost` to announce the endpoint.

## 0.57.2-alpha

- **An at-least-once tommand the endpoint can't deserialize is marked failed at its first try.** A nontransactional
  tommand was deserialized as its handling began, and nothing caught what that threw: one tommand the endpoint couldn't
  read stopped the endpoint, and the other endpoints of its host, at every start. Now its failed try is recorded, and it is
  marked failed with an empty result, since neither its `RetryPolicy` nor its `OnGivingUp` can be asked without the
  tommand. Under `RetryPolicy.RetryForever` it is tried again, for a deployment that can read it, as an exactly-once
  tessage is.

## 0.57.1-alpha

- **An exactly-once tessage the endpoint can't deserialize is marked failed at its first try.** Its body was deserialized
  inside the try that runs its handlers, so the endpoint's retry policy tried it again, by default for five minutes, while
  every tessage behind it waited, though no try can mend a body the endpoint can't read. Now the endpoint goes on with the
  tessages behind it at once, and the tessage is listed failed, to be retried once a deployment can read it. Under
  `RetryPolicy.RetryForever` it keeps its place, as that policy keeps the order whatever it costs. A tevent an observer
  takes is read as it arrives, as before, where a body the endpoint can't read stops it.

## 0.57.0-alpha

- **Breaking: built against the packages that mark a bux BX, not CE:** BX marks a bux, our word for beautifying,
  simplifying extensions for another library. They are Compze.Internals.SystemBX 0.37.0-internal, which was
  Compze.Internals.SystemCE, and Compze.SystemBX 0.5.0-beta, which was Compze.SystemCE, with Compze.Unit 0.8.0 and the
  Threading family 0.29.0, released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities). What code
  of yours that uses them renames:
  - `using Compze.SystemCE;` for `Unit` becomes `using Compze;`, needed only outside a namespace under `Compze`, and
    `using static Compze.SystemCE.UnitStatics;` becomes `using static Compze.UnitStatics;`.
  - The namespaces `Compze.SystemCE` and `Compze.Internals.SystemCE` become `Compze.SystemBX` and
    `Compze.Internals.SystemBX`, and each `CE` below them `BX`, such as `Compze.Internals.SystemBX.LinqBX`.
  - Their classes' `CE` becomes `BX`: `LazyCE` is `LazyBX`, `StringCE` is `StringBX`, and so on; `IAsyncLockCE` is `IAsyncLock`.
  Their changelogs list each.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.Logging 0.14.0-alpha (was 0.13.0-alpha), Compze.Threading 0.29.0 (was 0.28.0), Compze.Threading.Interprocess 0.29.0-alpha (was 0.28.0-alpha), Compze.TypeIdentifiers 0.14.0-alpha (was 0.13.0-alpha), Compze.Underscore 0.8.0 (was 0.7.0), Compze.Unit 0.8.0 (was 0.7.0). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Abstractions 0.18.0-alpha (was 0.17.0-alpha), Compze.DependencyInjection 0.25.0-alpha (was 0.24.0-alpha), Compze.Tessaging.Abstractions 0.27.0-alpha (was 0.26.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.56.2-alpha

- **A dynamic observer created while a unit of work commits observes it.** Since 0.52.4-alpha a unit of work takes its
  places in the observers' queues as it prepares to commit. A dynamic observer created between then and the end of its
  commit got no place in it, and a read made then didn't see its changes either, since they are made as it commits: code
  that created an observer, then read what the tevents change, lost that change for good. Such an observer now takes a
  place for each unit of work whose commit is under way, in the order they took theirs, and a unit of work that rolls back
  withdraws it. `IDynamicTeventObservers.ObserveTevents` promises the tevents of every unit of work that commits after it
  returns.

## 0.56.1-alpha

- **An exactly-once endpoint that owes a receiver a tessage it can no longer deserialize starts, and delivers it.** As it
  started, an endpoint deserialized every tessage its outbox still owed a receiver, though it sends the stored body as it
  is. A body the endpoint could no longer read, as after a deployment that changed a tevent's class, stopped the endpoint
  on a fatal failure, and nothing more went out from it. It now sends the body as it stored it, for the receiver to read.

## 0.56.0-alpha

- **A sender delivers the exactly-once tessages waiting for a receiver in batches.** The delivery stream to each receiver
  sent one tessage at a time: it waited for the receiver to admit it, and marked it received, before it sent the next. Now
  one exchange carries the run of consecutive tessages waiting at the head of the stream, up to 100 tessages or a million
  characters of their bodies. The receiver admits them in one transaction, and the sender marks them received in one.
  - **A tessage that finds the stream free goes alone, at once,** as before: there is no timer, and no batch size to fill.
  - **What it gains, measured on the prototype:** a pair handles 1.2 to 2.7 times as many tevents a second, as many as its
    sender publishes, and a backlog, such as what waits for a receiver that comes back, goes through 2 to 7 times as fast.
  - **Exactly-once delivery in order holds as before:** the receiver admits each tessage of a batch by the rule it admitted
    one by, so it admits a batch whole, apart from tessages it already had, or refuses it whole.
- **Every endpoint of a system takes this version together.** Batches travel in version 6 of the transport protocol, so
  peers of 0.55.1-alpha and earlier refuse peers of this version, and a call between them fails with
  `EndpointSpeaksAnotherProtocolVersionException`. A pipe's name now begins `Compze.v6.`. Upgrade all of a system's
  endpoints at once.

## 0.55.1-alpha

- **An endpoint's stop runs in no transaction, whoever starts it.** The stop of an endpoint asked to hand over to another
  process ran with the completed transaction scope of the watch that started it as its ambient one, where reading
  `Transaction.Current` would have thrown. Nothing read it there, so nothing a consumer sees changes.

## 0.55.0-alpha

- **A caller can tell that a call failed because the endpoint speaks another version of Compze's transport protocol.**
  `EndpointSpeaksAnotherProtocolVersionException` is public, with the version each of the two processes speaks:
  `ThisProcessSpeaks` and `TheEndpointSpeaks`. As before, it is the `InnerException` of the `TessageNotExecutedException`
  that such a call fails with. A process that launches the endpoint can catch it, replace the endpoint's process with one
  that runs its own Compze packages, and call again.

## 0.54.1-alpha

- **An exactly-once publish or send in an asynchronous unit of work holds no thread through its database writes again.**
  Since 0.53.0-alpha the outbox wrote the rows with synchronous commands as the unit of work prepared to commit. So the unit
  of work held its caller's thread through the writes and the commit, and callers that awaited several such units of work
  together had them run one after another: four sender and receiver pairs in one process got half as many tevents through.
  What an asynchronous caller gets back now:
  - **`PublishAsync`, `PublishAtAsync` and `SendAsync`** still return at once, once they have run the participation handlers
    and recorded what to write.
  - **A unit of work that `ExecuteUnitOfWorkAsync` runs,** as `IIndependentTeventPublisher` and `IIndependentTommandSender` and
    the inbox's handling run theirs, awaits the writes asynchronously just before it commits. Its task completes once it has
    committed, and holds no thread while the writes wait for the database.
  - **A synchronous unit of work, or one that a caller's own `TransactionScope` commits,** still writes them as it prepares to
    commit.
  - **A failure to write them** still fails the unit of work's commit, with a `TransactionAbortedException`.
  - **The order is unchanged:** the receiver's stream is still locked only for the commit, which still decides the order.

## 0.54.0-alpha

- **A receiver redeployed without a tessage's type no longer stops its sender's exactly-once stream to it for good.** When
  a receiver had admitted a tessage whose answer was lost, to a crash or a broken connection, and came back with an
  advertisement that no longer takes the tessage's type, the sender stranded the tessage, never having recorded its
  delivery. From then on the receiver refused every tessage the sender delivered to it, each declaring the last tessage
  before the stranded one as its predecessor. Now the receiver's refusal says which tessage it last admitted, and the
  sender records the stranded one as received, which it was, and goes on.
- **Peers of 0.53.0-alpha and earlier refuse peers of this version,** and so every process of a system takes it together.
  The refusal travels in version 5 of the transport protocol, so a pipe's name now begins `Compze.v5.`.

## 0.53.0-alpha

- **A unit of work that publishes or sends exactly-once and then goes on working no longer holds up the other units of work
  that publish or send to the same receiver.** The outbox wrote an exactly-once tessage's rows as it was published or sent,
  taking the lock of its receiver's delivery stream, which it held until the unit of work committed: that is what makes the
  stream's order the order its units of work committed in. So every other unit of work that published or sent to that
  receiver waited for the rest of its work: a handler that published before it did 20 ms of work was handled about 48 times a
  second, against about 870 when it published last, whatever its handling order. The rows are now written as the unit of
  work prepares to commit, and the lock is held for its commit alone. The stream's order is still the commit order. A tommand
  an endpoint sends itself, and a tevent it schedules, are written the same way, into its own inbox. What a consumer sees:
  - **A publish or send no longer waits** for another unit of work that published or sent to the same receiver and hasn't
    committed.
  - **A database failure to write the rows fails the unit of work's commit,** with a `TransactionAbortedException`, rather
    than the publish or send.
  - **The caller's cancellation token no longer reaches the write,** which happens at the commit. A publish or send whose
    token is cancelled before it returns still throws an `OperationCanceledException`, and its unit of work rolls back.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging.Abstractions 0.26.1-alpha (was 0.26.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.52.4-alpha

- **A best-effort subscriber receives the tevents of a publisher's units of work in the order they committed, also when one is slow to complete after its commit.** A unit of work's best-effort tevents went into each subscriber's queue by its commit hooks, which run after its database has committed, so a unit of work that had waited for its lock could have its tevents delivered first. A unit of work now takes its place in each subscriber's queue as it prepares to commit, and its tevents are delivered once it has committed. A queue full at publish still fails the publish.
- **Observers observe a unit of work's tevents in the order the units of work committed, also when one is slow to complete after its commit.** A unit of work's tevents were queued for its observers by its commit hooks, which run after its database has committed. A unit of work that had waited for its lock, such as one on the same taggregate, could commit and run its hooks first, and its tevents were then observed first. A unit of work now takes its place in each observer's queue as it prepares to commit, and its tevents are observed once it has committed.

## 0.52.3-alpha

- **Tessages that keep failing no longer keep an exactly-once endpoint from handling others.** An endpoint's inbox runs at
  most 20 handlings at once, and a tessage counted as one of them from its first try until it was handled or marked failed,
  also while it waited to be tried again, when none of its code runs. So twenty failing tessages whose handlers chose
  `HandlingOrder.None` stopped the endpoint from handling anything else for as long as they were retried: 5 minutes by
  default, and for ever with `RetryPolicy.RetryForever`. A tessage waiting to be tried again is now none of the 20. It
  takes its place among them again when its next try is due, ahead of the tessages not yet started, waiting for room if 20
  run. A waiting tessage that keeps its place in the handling order still holds up the tessages behind it in that order.

## 0.52.2-alpha

- **An exactly-once tessage is handled, and observed, before the tessages its sender sent after it, also when the sender's connection breaks while the receiver registers it.** The receiver saved an arriving tessage, and only then took it into its handling order and its observers' queues. A sender whose connection broke between the two delivered the tessage again on a new connection, was told the receiver had it already, and delivered the next one, which could be handled, and observed, before it. The receiver now registers one tessage of a sender at a time, so it answers such a redelivery only once the tessage has its place.

## 0.52.1-alpha

- **An endpoint serving over TCP no longer stops when a client reconnects at the wrong instant.** An endpoint closes a client's connection itself when the client opens a newer one. When that close came just as the endpoint began its next read on the older connection, the read failed in a way the endpoint did not take for the connection's end: the endpoint stopped on a fatal failure, and its host stopped its other endpoints. Now a read or a write that fails once the endpoint has closed the connection itself ends the endpoint's serving of that connection, and nothing else, whatever the transport threw.

## 0.52.0-alpha

- Compze.Threading.Interprocess now releases independently. Its 0.28.0-alpha release requires exactly Compze.Threading 0.28.0.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.Logging 0.13.0-alpha (was 0.12.0-alpha), Compze.Internals.SystemCE 0.36.0-internal (was 0.35.0-internal), Compze.Threading 0.28.0 (was 0.27.0-alpha), Compze.Threading.Interprocess 0.28.0-alpha (was 0.27.0-alpha), Compze.Underscore 0.7.0 (was 0.6.1-beta), Compze.Unit 0.7.0 (was 0.6.1-beta). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Abstractions 0.17.0-alpha (was 0.16.0-alpha), Compze.DependencyInjection 0.24.0-alpha (was 0.23.0-alpha), Compze.Tessaging.Abstractions 0.26.0-alpha (was 0.25.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.51.1-alpha

- **A process refused an exactly-once endpoint names the domain database the endpoint's process lock is in, and its server,** as a connection to the database names them, so that whoever reads the refusal can go straight to that server's live locks: "Endpoint 'Orders' (…) is already running in another process: its process lock in the domain database Orders on server DBSERVER1 is held for running the endpoint Orders, by process 4242 (Orders.Host) on SERVER7, since …". Each `EndpointAlreadyRunningInAnotherProcessException` names it so, those of an endpoint that hands over between processes too. They named only the holder. None names the connection string, nor anything else of it, such as a password.
- **The refusal of an endpoint whose lock's holder recorded nothing names the second cause:** besides a process that took the lock this instant, a record that is gone, as when the domain database was emptied while the lock was held, such as by a pool that emptied the database while a test still used it. It said only the first, which misled.

## 0.51.0-alpha

- **An assertion that passes no longer builds anything of its failure message.** Those whose messages hold values built the
  message's closure on every call, also when the assertion passed; they now take Compze.Contracts 0.8.0's interpolated message,
  which is formatted only when the assertion fails. The exceptions and their messages are as before.
- **Requires newer minor versions of other Compze packages:** Compze.Contracts 0.8.0 (was 0.7.3), Compze.Internals.Logging 0.12.0-alpha (was 0.11.2-alpha), Compze.Internals.SystemCE 0.35.0-internal (was 0.34.0-internal), Compze.TypeIdentifiers 0.13.0-alpha (was 0.12.2-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Abstractions 0.16.0-alpha (was 0.15.0-alpha), Compze.DependencyInjection 0.23.0-alpha (was 0.22.0-alpha), Compze.Tessaging.Abstractions 0.25.0-alpha (was 0.24.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.50.0-alpha

- **Built against the Threading family 0.27.0-alpha,** released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities). Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.34.0-internal (was 0.33.0-internal), Compze.Threading 0.27.0-alpha (was 0.26.0-alpha), Compze.Threading.Interprocess 0.27.0-alpha (was 0.26.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Abstractions 0.15.0-alpha (was 0.14.0-alpha), Compze.DependencyInjection 0.22.0-alpha (was 0.21.0-alpha), Compze.Tessaging.Abstractions 0.24.0-alpha (was 0.23.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.49.0-alpha

- **New: a typermedia tommand whose handler runs outside any unit of work, as a tuery's does.** Declare it an `INonTransactionalTypermediaTommand`, and register its handler in the endpoint declaration's new `RegisterNonTransactionalTypermediaTommandHandlers` override, through `INonTransactionalTypermediaTommandHandlerRegistrar`, or through `ITypermediaHandlerRegistrar.NonTransactionalTommands`. A tommand that acts outside the database, such as starting a process or running Git, is then one call, answered when its handler returns, with no transaction around it to roll back after 45 seconds:
  - the handler runs in a fresh scope with no transaction, once for each post, and is never run again, not even after a deadlock;
  - its failure reaches the caller as `TessageHandlerFailedException`, and what it did before it threw stays done;
  - at the call's deadline its token is cancelled, and the caller gets `TessageOutcomeUnknownException` at once, while the handler runs on until it returns;
  - it takes its dependencies as parameters, up to fifteen, each resolved from its scope, and the call's `CancellationToken` as an optional last parameter, with up to fourteen dependencies then;
  - to record something before it acts, it executes a strictly-local tommand through `IIndependentLocalTypermediaNavigator`, which commits in a unit of work of its own.
- **Breaking: `IRemotableTypermediaNavigator.Post` and `PostAsync`, and the extension methods `Post` and `PostOn` of `NavigationSpecificationTessageExtensions`, take an `IRemotableTypermediaTommand`,** the common base of both kinds of remotable typermedia tommand, instead of an `IAtMostOnceTypermediaTommand`. Code that posts compiles unchanged; code compiled against an earlier version that calls them must be compiled again.
- **Registering, through `ITypermediaTommandHandlerRegistrar`, a handler for an `INonTransactionalTypermediaTommand`, or for an `IRemotableTypermediaTommand` that is neither kind, fails at registration, naming where it belongs.** So does registering a non-transactional handler for a tommand that must be handled transactionally.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging.Abstractions 0.23.0-alpha (was 0.22.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.48.5-alpha

- **The fatal failure of an endpoint that receives a tevent of a type it doesn't map says *tapi* where it said "contract assembly":** the tevent's type is new in a newer version of its tapi, the assembly that declares it, and the message says to upgrade the endpoint to that version of the tapi. `EndpointDeclaration<TIdentity>`'s doc comment says tapi too. Nothing else changed.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging.Abstractions 0.22.1-alpha (was 0.22.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.48.4-alpha

- **The testing host's disposal, when its endpoints don't come to rest within its ten seconds, says what each tessage still in flight waited for:** for each sender's exactly-once delivery stream and each endpoint that holds it, since when, and what the holder is doing, such as an exactly-once delivery stream reading the predecessor's sequence number or posting the tessage, or an inbox claiming the tessage or running its handlers, and for how long. Until now it named only the holders.
- **Internal: the inbox's read of the interned type ids of its rows is a query and a row selection,** for the SQL layers' reading operation in Compze.Sql.Common. Nothing else a consumer of this package sees changed.

## 0.48.3-alpha

- **A connection to an endpoint that runs out of its ten seconds' patience while it opens logs a warning,** naming the endpoint's address and whether it waited for the connect or for the endpoint to answer the negotiation. The requests that waited for the connection are sent over a new one, as before; when that one worked, nothing told that they had waited ten seconds first.
- **Requires newer minor versions of other Compze packages:** Compze.TypeIdentifiers 0.12.0-alpha (was 0.11.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.48.2-alpha

- **Fixed: an endpoint that stops on a fatal failure of its own machinery while its start runs fails the start with that failure, not with an `OperationCanceledException`,** such as the `RemoteCallCanceledException` of the initial discovery the stop interrupted, which the start's caller read as its own cancellation, though nothing it did ended the start, and which said nothing of the failure. `IEndpoint.StartAsync` now throws once the endpoint has stopped, with an exception that says a fatal failure of the endpoint ended its start and names the endpoint, whose inner exception is what `IEndpoint.Stopped` faults with. `IEndpointHost.StartAsync` names that failure for the endpoint too.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.33.0-internal (was 0.32.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.48.1-alpha

- **Docs: `IEndpointHost.StartAsync` says what it throws when endpoints fail to start:** an `AggregateException` of their failures, whose message names each endpoint that failed, with the type of its failure.

## 0.48.0-alpha

- **`EndpointId` and `IEndpointIdentity` moved to the assembly Compze.Tessaging.Abstractions, in their namespace `Compze.Tessaging.Endpoints`,** so that a contracts assembly can name an endpoint without this package. Code that names them compiles unchanged, as this package depends on Compze.Tessaging.Abstractions, and compiled code keeps working: this assembly forwards both types there, with `[TypeForwardedTo]`. Their assembly-qualified names changed, which a consumer that stores such a name would notice.
- **Breaking, for code compiled against an earlier version that calls `NavigateOn`: `NavigationSpecification` and `NavigationSpecification<TResult>` moved to the assembly Compze.Tessaging.Abstractions, in their namespace `Compze.Tessaging.Typermedia`, and their `NavigateOn` is an extension member of `NavigationSpecificationTessageExtensions` here, of the same name and parameters,** so that a contracts assembly can publish navigations without this package. Code compiles unchanged where `Compze.Tessaging.Typermedia` is in scope, as it is wherever `IRemotableTypermediaNavigator` is named; an assembly compiled against an earlier version that calls `NavigateOn` fails with a `MissingMethodException` until it is compiled again. Other compiled code keeps working: this assembly forwards both types there, with `[TypeForwardedTo]`. Their assembly-qualified names changed too.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging.Abstractions 0.22.0-alpha (was 0.21.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.47.0-alpha

- **A registered endpoint address the endpoint keeps failing to connect to is logged once per run of failures, not at every reconciliation pass, once a second:** the first failure, at Warning as before, each later failure that differs from the one logged before it, and, at Info, the connection that succeeds again. An address that leaves the registry ends its run.
- **Work retried after a failure logs the failure once per run of failures, not at every retry:** the first failure, at the level it had before, each later failure that differs from the one logged before it, and the retry that succeeds:
  - an exactly-once delivery that fails, at Warning, for the tessage it tries again, and its delivery at Info;
  - a probe of a peer that best-effort delivery is paused for, at Warning; the probe the peer answers is logged at Info as before;
  - an invocation of a best-effort subscription notification handler, at Error, and the invocation that succeeds again at Info.
- **An endpoint that hands over between processes logs its failed looks for an ask in other words:** still once per run of them, at Error, and the look that succeeds again at Info, now without counting the failed looks and their time, which the log's timestamps tell.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.32.0-internal (was 0.30.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.46.0-alpha

- **Built against the Threading family 0.26.0-alpha,** released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities). Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.30.0-internal (was 0.29.0-internal), Compze.Threading 0.26.0-alpha (was 0.24.0-alpha), Compze.Threading.Interprocess 0.26.0-alpha (was 0.24.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Abstractions 0.14.0-alpha (was 0.13.0-alpha), Compze.DependencyInjection 0.21.0-alpha (was 0.20.1-alpha), Compze.Tessaging.Abstractions 0.21.0-alpha (was 0.20.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.45.0-alpha

- **New: `ExactlyOnceEndpointBuilder.WhenAskedToHandOver(Func<IRootResolver, CancellationToken, Task> work)`: work that an endpoint declared with `HandsOverBetweenProcesses` runs when another process asks for it, before it stops to hand itself over,** so that the application can stop what it runs through the endpoint outside its handlers, such as loops, timers or hosted services, as it does before calling `StopAsync`. Without it, such work learned of a hand-over only from `Stopped`, once the endpoint's container was disposed, and its publishes and sends during the stop were refused. The work runs while the endpoint still runs fully, so it can still publish and send, and the endpoint waits for it to end, however long it takes; its time counts against the asking process's `waitingAtMost`. Its cancellation token is cancelled once no process asks for the endpoint any more, as when the asking process gave up waiting, and once a stop that began meanwhile is forced. Once it has ended, the endpoint stops and hands itself over as before, whatever it threw, and `Stopped` faults with what it threw. Several run in the order declared, each whatever the ones before it threw. An ask during the endpoint's start interrupts the start, as before, without running the work. Declaring it without `HandsOverBetweenProcesses` is refused as the endpoint is built.
- **A stop that an application begins while an endpoint runs its work when asked to hand over waits for that work,** within the stop's grace, and forcing the stop cancels the work's token. What the work threw, the stop reports, without being forced by it.
- **A start that completes just as another process asks for the endpoint now throws, as one the ask interrupts earlier does,** where it could return as started while the endpoint handed itself over: an application never begins its work through an endpoint that then hands itself over without running its work when asked to hand over.

## 0.44.1-alpha

- **Built against Compze.SystemCE 0.1.0-beta,** released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities), where the conveniences of Compze.Internals.SystemCE that it uses moved. Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.29.0-internal (was 0.28.0-internal), Compze.TypeIdentifiers 0.11.0-alpha (was 0.10.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DependencyInjection 0.20.1-alpha (was 0.20.0-alpha), Compze.Tessaging.Abstractions 0.20.1-alpha (was 0.20.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.44.0-alpha

- **Breaking: `IUnitOfWorkTeventPublisher` and `IIndependentTeventPublisher` refuse a taggregate's tevent, wrapped in its wrapper tevent or not, with an `ArgumentException`,** from `Publish` and `PublishAsync` alike, as `PublishAt` already did. So does `TommandHandlerResult`, given one to publish when its tommand completes. Only the taggregate publishes its tevents: published from anywhere else, a taggregate's tevent changes no taggregate, and tells subscribers of a change that never happened. Compze.Teventive's warning CompzeTeventive0007 catches it at build time; the refusal also catches what the warning can't see, such as a tevent held as an `ITevent`. Have the taggregate publish it, or publish a plain tevent instead. A taggregate store publishes its taggregates' tevents as before, through a publisher of its own, from Compze.Teventive 0.23.1-alpha: upgrade Compze.Tessaging.Abstractions, Compze.Tessaging and Compze.Teventive together.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging.Abstractions 0.20.0-alpha (was 0.19.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.43.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging.Abstractions 0.19.0-alpha (was 0.18.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.43.0-alpha

- **Breaking: an exactly-once endpoint keeps its process lock until it is disposed: `StopAsync` no longer releases it.** Its disposal disposes its container, then releases the lock, as a hand-over between processes does, so another instance claims the endpoint only once whatever the container held, such as a memory image state store, is free. A host, or a test, that starts an endpoint anew in the same process must dispose the old instance first: one only stopped still holds the endpoint, so the new instance's start is refused, or, declaring `HandsOverBetweenProcesses`, waits for that disposal. A cancelled or failed start stops the endpoint, and its disposal releases the lock too. So the test databases of Compze.Sql.*.Testing go on a root container that outlives the endpoint, with the endpoint in a clone of it, as their packages say: an exactly-once endpoint whose own container holds them now fails its disposal, saying so, as that disposal closes the session of the endpoint's process lock before the endpoint releases it.

## 0.42.0-alpha

- **New: `ExactlyOnceEndpointBuilder.HandsOverBetweenProcesses(WaitTimeout waitingAtMost)`: an exactly-once endpoint hands over between its processes,** as when a new version of an application replaces the running one. A new process's start asks the process that runs the endpoint to hand it over, through the endpoint's domain database, so across machines too, and waits at most `waitingAtMost`, which is positive and finite. Asked, the running endpoint stops as `StopAsync` does, disposes its container, then releases its process lock, and `IEndpoint.Stopped` completes, so the application can end its process on it. The container's disposal has two minutes of its own, apart from the stop's 30 seconds to drain, unless the stop is forced, by a cancelled token or a fatal failure: then it has the five-second final join, as the rest of the stop has, so a fatal failure during a slow disposal faults `Stopped` at once. Should another process ask while the endpoint starts, the start throws an exception that says so, and the endpoint hands itself over. The new process then finds free whatever the old one's container held, such as a memory image state store, and handles the tessages the old one left, in their order. Each process that should take the endpoint over, or give it up, declares it: one that doesn't is refused at once, as before, and isn't asked. A start refused says whether the running process didn't answer its ask, or another process asked all the time it waited. An endpoint that declares it looks for an ask every half second, with one statement that takes nothing; a stop cuts a look short, and failed looks are logged once per run of them.
- **New: `ExactlyOnceEndpointBuilder.WhenClaimed(Func<IRootResolver, CancellationToken, Task> work)`: work that runs each time the endpoint starts, once it is claimed and its storage is ready, before it handles anything or listens,** such as a memory image state store's first load: it runs while this process alone runs the endpoint. What it publishes or sends in a unit of work is delivered exactly once and in order, as from any other, to the peers the endpoint has met before. Several run in the order declared. Work that throws fails the start, which stops the endpoint.
- The refusal of a start whose endpoint runs in another process names `HandsOverBetweenProcesses`.

## 0.41.0-alpha

- **A stop that fails in several of its phases ends in an `AggregateException` whose message says so,** where its message was .NET's default, "One or more errors occurred." What it holds, and in what order, is unchanged: the stop, and an endpoint's disposal, gather their failures through Compze.Internals.SystemCE's `FailureGatherer`.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.28.0-internal (was 0.26.0-internal), Compze.TypeIdentifiers 0.10.0-alpha (was 0.9.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DependencyInjection 0.20.0-alpha (was 0.19.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.40.3-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging.Abstractions 0.18.1-alpha (was 0.18.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.40.2-alpha

- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.26.0-internal (was 0.24.0-internal), Compze.TypeIdentifiers 0.9.0-alpha (was 0.8.1-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging.Abstractions 0.18.0-alpha (was 0.17.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.40.1-alpha

- Internal: comparisons go through Compze.Internals.SystemCE's ordinal helpers, and the transport's exception for a tessage type it can't carry names the type and says which kinds it carries. Nothing changes for consumers.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.24.0-internal (was 0.22.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DependencyInjection 0.19.1-alpha (was 0.19.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.40.0-alpha

- **An endpoint's tommand runner locks are a process lock family, `IProcessLockFamily` of Compze.Threading.Interprocess, in `locks` in the folder of tommand runner locks, and the lock domain has a new id, in `domain.id`.** Starts of different endpoints never wait for each other: every start used to wait for every other on the machine, for `lock-domain.lock`, retrying every 50 ms. A runner lock's files are deleted as its endpoint stops, and those of a process that died, at another process's first start. `lock-domain.lock` and the sweep that held it while it went through the whole folder are gone.
- **New: `ExactlyOnceEndpointBuilder.KeepTheTommandRunnerLocksIn(DirectoryInfo)` names the folder of the endpoint's tommand runner locks,** where it was always `Compze/TommandRunners` in the local application data folder of the account running it, which stays the default. Declared at most once. For a deployment whose local application data isn't on a persistent volume, or a program that hands its components the folders they keep files in. Every process that may run the endpoint against the same store on the machine must name the same folder.
- **Upgrading from 0.39 or earlier:** this version is a lock domain of its own, so the endpoint's database refuses it the endpoint's tommands while an earlier version's generation is open, and an earlier version in turn while this one's is.
  - **Stop the earlier version cleanly, then start this one.** Never run the two against the same store at once.
  - **A generation an earlier version left open as its process died on this machine, this version takes over itself,** once the earlier version's runner lock, taken under its `lock-domain.lock`, proves no process of it runs the endpoint: no manual step. That migration is temporary: a later release removes it, and will say to upgrade through this one.
  - **Once no earlier version runs on the machine,** delete what they kept in the folder: `lock-domain.id`, `lock-domain.lock`, and the `*.lock` and `*.lock.holder` files beside them. Not `domain.id` and not `locks`.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.22.0-internal (was 0.21.1-internal), Compze.Threading 0.24.0-alpha (was 0.20.0-alpha), Compze.Threading.Interprocess 0.24.0-alpha (was 0.20.0-alpha), Compze.TypeIdentifiers 0.8.0-alpha (was 0.7.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Abstractions 0.13.0-alpha (was 0.12.0-alpha), Compze.DependencyInjection 0.19.0-alpha (was 0.18.0-alpha), Compze.Tessaging.Abstractions 0.17.0-alpha (was 0.16.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.39.0-alpha

- **Breaking: `LocalTessagingEngineBuilder` is internal. A plain container's engine is declared through `ILocalTessagingEngineBuilder`, which `EndpointBuilder` implements too,** so one method that takes it declares an application's handlers for a plain container and for an endpoint. `LocalTessagingEngineRegistrar.LocalTessagingEngine` takes an `Action<ILocalTessagingEngineBuilder>`. Where you name `LocalTessagingEngineBuilder`, name `ILocalTessagingEngineBuilder`.
- **`IDynamicTeventObservers.ObserveTevents` returns an `IDynamicTeventObservation`, still an `IDisposable`. Its `EndAsync` ends the observers, as disposing does, then waits, holding no thread, until no call of theirs is under way:** for an observer whose call publishes, which must be done before the engine or the endpoint stops, since the stop refuses its publication. Its task completes on the thread that runs the end of that call, so a caller may block on it. Called from inside its own observers' calls, it throws an `InvalidOperationException` at once. Disposing still doesn't wait.
- **`ILocalTessagingEngine.Stopped` completes when the engine has stopped,** and faults with what the stop failed on, or with the fatal failure that stopped it.
- **Breaking: a plain container's engine stops on a fatal failure in its own machinery,** such as the queue of an observer failing outside the observer's call. Publishing then fails with that failure as its cause, `Stopped` faults with it, and `AwaitNoTessagesInFlightAsync` throws it. Before, the failure was logged as an endpoint stopping, and nothing stopped.
- **Breaking: `ILocalTessagingEngine.StopAsync` is final once begun.** Cancelling its token forces the stop rather than undoing it. A stop still waiting 30 seconds after it began, and five more once forced, throws a `TimeoutException` naming the observers still observing, rather than an `AwaitingConditionTimeoutException`; the stop goes on, and `Stopped` faults with the same exception once it has ended. Before, a stop that was cancelled or overran was undone, and the engine went on publishing.
- **Breaking: a unit of work that disposes the plain container it has published through rolls back,** with an exception that says why: nothing commits through a stopped engine. Before, it committed, then failed after its commit, and its tevents were never observed.
- **Breaking: `IEndpoint.StopAsync`, or disposing an endpoint, in a unit of work that has published or sent through the endpoint, throws an `InvalidOperationException` at once,** and the endpoint goes on running: the stop would wait for that unit of work, which can't end before the stop does. Before, the stop waited 35 seconds and then threw a `TimeoutException`.
- **An observer whose queue fails outside the observer's call no longer leaves an endpoint unable to stop.** The queue ends itself, dropping what was queued for it, and the fatal failure names the observer and how many observations it dropped. Before, the endpoint's stop never completed, and an exactly-once endpoint kept its process lock until its process exited.

## 0.38.0-alpha

- **Breaking: `TommandExecutionPolicy.OnGivingUp` is handed an `IGivingUpContext` in place of the `HandlingFailure`.** Its `Failure` is the failure of the tommand's last try, as before, and its `TimeProvider` is the endpoint's clock, the one its container registers and the inbox times the tommand's tries by: so a result can record a time by that clock, such as when to try again, and a test's `FakeTimeProvider` moves it. `(tommand, failure) => ...` becomes `(tommand, givingUp) => ...`, reading `givingUp.Failure`. Only Compze implements `IGivingUpContext`, so it can give more later without breaking anyone.

## 0.37.1-alpha

- **An endpoint over named pipes starts and stops with less work: it keeps 4 listening instances of its pipe ready for clients to connect to, where it kept 2 for each processor, and at least 8.** A client keeps one connection to an endpoint and shares it among all its calls, so a few instances are enough. On Windows, the clients of a burst beyond 4 wait a moment for an instance to be free, as those beyond the old count always did. On other systems, where .NET's pipes are Unix domain sockets, a burst waits in the socket's queue whatever the count.

## 0.37.0-alpha

- **An endpoint stops on a fatal failure when serving a connection fails on anything but the connection's own end or a malformed frame.** Before, such a failure ended the conversation and nothing saw it: the client saw its connection close, and the endpoint logged nothing. An I/O failure counts as the connection's end only by its error code: the client closed the connection or vanished, or the endpoint closed it itself.
- **Breaking: a typermedia tommand's handler that throws is run again only when the endpoint's domain database chose its unit of work as a deadlock's victim,** which the database's own error code tells, up to five times in all. Every other failure reaches the caller at once. Before, every failure but a missing nested handler ran it again, up to five times, and so repeated what it did outside its transaction, such as an email sent, for a bug it met every time. An endpoint without a domain database never runs a handler again.

## 0.36.0-alpha

- **A plain container disposed without `ILocalTessagingEngine.StopAsync` has every tevent committed before its disposal observed, as `ILocalTessagingEngine`'s documentation says:** the container stops the engine as the first step of its disposal, while it still begins the scopes the observers run in. Before, the container began refusing those scopes first, so every observation still queued was lost, with an `ObjectDisposedException` that only the log saw. Like `StopAsync`, the disposal so waits for a unit of work that has begun publishing to commit or roll back, unless the disposal runs in it: a unit of work that disposes its own container and then commits fails, after its commit, saying that no observer will observe its tevents.
- **A generic host given the container through `MicrosoftServiceProviderFactory` or `CompzeAutofacServiceProviderFactory` stops the engine as its disposal begins too,** since disposing the service provider those factories hand it now disposes the container: it keeps the observations a plain container does.
- **Breaking: the service provider of the container that underlies Compze's, disposed directly, bypasses Compze's container and so the engine's stop. If the observers had observations left to make, that disposal now throws an `InvalidOperationException` that says how many it dropped,** and a unit of work that commits afterwards fails after its commit. Before, they were lost silently.
- **Breaking: `ILocalTessagingEngine.StopAsync`, called in a unit of work that has published through the engine, throws an `InvalidOperationException` at once,** and the engine goes on running: the stop waits for every such unit of work, and this one can't end before the stop does. Before, the stop hung until the unit of work's transaction timed out.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DependencyInjection 0.18.0-alpha (was 0.17.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.35.0-alpha

- **Breaking: once an engine's stop has begun, a unit of work that would begin publishing a tevent or sending a tommand through it is refused, at the publish or the send, with an `InvalidOperationException` that names what stopped, and rolls back.** An endpoint's stop, `IEndpoint.StopAsync` or its disposal, closes the endpoint to such units of work once its inbox has drained, and waits for those that began before to commit or roll back, before it drains the observers and releases its process lock. `ILocalTessagingEngine.StopAsync` does the same for a plain container's engine, which refused a publish only once its stop had completed. Before, a unit of work that the application ran itself through a stopped endpoint's container, such as a tommand through `IIndependentLocalTypermediaNavigator`, committed. Its caller then got a `router is stopped` failure although its work had committed, so a caller that tried again did the work twice. Its observers observed it, or, if the container's disposal had begun, lost it, with an `ObjectDisposedException` thrown at the disposal. And an exactly-once endpoint could write an outbox row after its next process had loaded its backlog, which held that process's delivery to the row's subscribers until it reconnected to them.
- **Breaking: `IIndependentLocalTypermediaNavigator` refuses a tommand before its handler runs, once the engine's stop has begun.** A tuery still runs.
- **Breaking: an observer, or a loopback tommand, that would begin publishing or sending while the stop drains the observers is refused too.** The observer's failure is reported as any observer's is. So stop the work that runs through an endpoint, or let it end, before stopping the endpoint: the stop waits, within its 30 seconds, for a unit of work that has begun publishing or sending.
- **A tevent or tommand that a unit of work commits to the outbox after the endpoint's stop has stopped its router no longer fails the unit of work after its commit:** it waits in the outbox, and the endpoint's next start delivers it.

## 0.34.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DependencyInjection 0.17.1-alpha (was 0.17.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.34.0-alpha

- **Breaking: the administration's times are `DateTimeOffset`s, with offset zero:** `FailedTessage.MarkedFailedUtc` and `ITessageMarkedFailed.MarkedFailedUtc` are `MarkedFailedAt`, `IAdministrationTeventsMayHaveBeenMissed.ReadFailedTessagesFromUtc` is `ReadFailedTessagesFrom`, and `EndpointAdministration.FailedTessagesMarkedSince` and `FailedTessagesOf` take a `DateTimeOffset`.
- **Breaking: an endpoint's inbox runs on the endpoint's clock, the `TimeProvider` in its container, `TimeProvider.System` unless you register one.** When a scheduled tevent comes due, the times of failure marks, the delay before a failed tessage is tried again, how long a tessage has been failing, which a retry policy's time limit is measured against, and a nontransactional tommand handler's try limit all follow it. The delays between tries and the failing time ran on the machine's time before, whatever the inbox's clock. A test that registers Microsoft's `FakeTimeProvider` (Microsoft.Extensions.TimeProvider.Testing) moves them all, and moving it to or past a time something is due at wakes the inbox before the move returns; a test that freezes it holds back a failing tessage's next try until it moves it. Compze's own waits, such as for locks, connections and transport deadlines, stay on the machine's time.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Abstractions 0.12.0-alpha (was 0.11.0-alpha), Compze.DependencyInjection 0.17.0-alpha (was 0.16.0-alpha), Compze.Tessaging.Abstractions 0.16.0-alpha (was 0.15.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.33.5-alpha

- **A tommand an exactly-once endpoint sends itself can no longer leave the endpoint unable to stop when registering for the end of its sender's transaction fails.** The inbox counted the send among those its stop waits for, and then registered for the end of the sender's transaction, which ends it there. Registering throws when that transaction is already disposed. The send then failed, but the count stayed up, and every later stop of the endpoint waited for it until the 5 seconds a forced stop allows had passed, and kept the endpoint's process lock. Now a failed registration takes the send back off the count before the send throws.

## 0.33.4-alpha

- **A forced stop that times out names the units of work the application runs itself that it still waits for, and when each of its phases began.** Before an exactly-once endpoint releases its process lock, its stop waits for each unit of work that sent the endpoint a tessage to end. It cancels and joins the units of work the endpoint runs, but not those the application runs itself, such as through `IIndependentLocalTypermediaNavigator` or `IIndependentTommandSender`. When such work kept a stop past the 5 seconds a forced stop allows, the `TimeoutException` said only that the endpoint was "still joining durable admissions and settling process ownership". It now names each such unit of work by what it sent the endpoint, the tommand or the tevent it scheduled, and says to stop that work, or wait for it to end, before stopping the endpoint. Every timeout of a forced stop also lists when each phase of the stop began, in milliseconds after the stop began.

## 0.33.3-alpha

- **An endpoint's stop no longer waits for other endpoints that use the tommand runner lock folder: a stop only releases its lock file, and each process deletes the lock files no process holds once, as it starts its first endpoint with nontransactional at-least-once tommand handlers.** In 0.33.2-alpha a stop deleted its lock file under the folder's `lock-domain.lock`, and every start held that lock while it went through the whole folder. With dozens of endpoints starting and stopping at once in one process, stops waited for the starts past the 5 seconds a forced stop allows, and failed. Now the folder holds at most the lock files of the endpoints started since a process last started its first, and a process's later starts hold `lock-domain.lock` only to take their own lock file. When the folder is large, as on a machine where an earlier version left many files, a process's first start is slow once, while it deletes them, and other processes' starts wait for it; stops never wait.

## 0.33.2-alpha

- **An endpoint with nontransactional at-least-once tommand handlers deletes its tommand runner lock file, and the holder description beside it, when it stops cleanly; and every start of such an endpoint deletes those that no process holds.** Every start left a file `<endpoint id>-<store id>.lock` and its `.holder` in `Compze/TommandRunners` under the account's local application data, one per store an endpoint ever ran with. A machine that ran many, such as one running specifications, gathered millions, and an endpoint's start then took tens of seconds. A lock file is now taken and deleted only under the folder's `lock-domain.lock`, so that no process can hold a deleted lock file while another holds the one created anew at its path. `lock-domain.lock` and `lock-domain.id` are never deleted. A process of an earlier version takes its lock file without `lock-domain.lock`: run no earlier version on the machine alongside this one.

## 0.33.1-alpha

- **An endpoint that listens over TCP binds its listener once more when Windows fails the bind to a free port with WSAENOBUFS (10055).** On Windows machines whose port tracker is on, as it is with Hyper-V, about one such bind in 16,000 failed so while thousands of ports were free, and the endpoint failed to start. A real shortage of ports still fails the start, with the second bind's failure. Each such retry logs a line at the information level.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.21.0-internal (was 0.20.1-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.33.0-alpha

- **An endpoint's disposal throws what its stop failed on only when disposal stopped the endpoint.** A failure that `IEndpoint.StopAsync` threw, or a fatal failure the endpoint stopped on by itself, which `IEndpoint.Stopped` reports, is no longer thrown again when the endpoint is disposed. Disposal still throws what nothing else reports: a failure releasing the endpoint's resources, failures on background threads, a fatal failure reported after the endpoint stopped, and what the stop failed on after `Stopped` reported a fatal failure while work was still running. A disposal that finds the stop's work still running after the stop timed out throws that timeout, as before. An owner that never awaits `Stopped` no longer learns at disposal of a fatal failure the endpoint stopped on: the endpoint logs it as Critical.
- **Internal: an endpoint tells whether it stopped on a fatal failure of its own,** which Compze.Tessaging.Hosting.Testing's `AwaitFatalStopOfAsync` awaits, and whose failure its host's disposal throws when no test awaited it.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.Logging 0.11.0-alpha (was 0.10.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.32.4-alpha

- **The tracker of tessages in flight keeps each failure of a tessage's handling with the tessage's type and the endpoint that marked it failed,** which Compze.Tessaging.Hosting.Testing's `AwaitHandlingFailureOfAsync` awaits. Nothing a consumer of this package sees changed.

## 0.32.3-alpha

- **An internal listener outside any endpoint,** which Compze.Tessaging.Hosting.Testing's `IEndpointThatFailsItsConnections` listens through. Nothing a consumer of this package sees changed.

## 0.32.2-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Abstractions 0.11.0-alpha (was 0.10.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.32.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DependencyInjection 0.16.0-alpha (was 0.15.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.32.0-alpha

- **Built against the Threading family 0.20.0-alpha,** now released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities), and with it Compze.Contracts 0.7.3, Compze.Unit 0.6.1-beta and Compze.Underscore 0.6.1-beta. Compze.Threading.Interprocess 0.20.0-alpha changes the file an interprocess object keeps, which this package keeps none of: the process locks it takes are as before. Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.Logging 0.10.0-alpha (was 0.9.1-alpha), Compze.Internals.SystemCE 0.20.0-internal (was 0.19.1-internal), Compze.Threading 0.20.0-alpha (was 0.17.0-alpha), Compze.Threading.Interprocess 0.20.0-alpha (was 0.18.0-alpha), Compze.TypeIdentifiers 0.7.0-alpha (was 0.6.1-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Abstractions 0.10.0-alpha (was 0.9.1-alpha), Compze.DependencyInjection 0.15.0-alpha (was 0.14.1-alpha), Compze.Tessaging.Abstractions 0.15.0-alpha (was 0.14.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.31.0-alpha

- **Breaking: `IEndpointAddressAnnouncer.RetractEndpointAddress` takes the `EndpointAddress` it retracts, with the `EndpointId`.** An announcer removes only that address, and leaves an address announced for the endpoint since, such as that of a newer instance of it. An endpoint retracts the address it announced. An announcer of your own removes the endpoint's address only when it is the one given.

## 0.30.0-alpha

- **A best-effort endpoint started again while its old instance still runs hands over to the new instance.** When the two instances meet through the registry they share, the one that started last runs on, and the registry, and so every other endpoint, lists only it. The other stops on a fatal failure that names the newer instance and the address it listens at, or its start fails with it. Before, across machines both stopped, and on one machine the old one stopped with a message calling it a misconfiguration. Which instance started last is told by the clocks of their machines, as for the order of their tevents. An exactly-once endpoint is unchanged: its process lock refuses a second instance at its start.

## 0.29.0-alpha

- **Breaking: Compze's transport protocol is at version 4.** Every process of a system whose endpoints and pure clients talk to each other upgrades together: a process of version 3 and one of version 4 refuse each other, each saying which version each speaks and which to upgrade. A best-effort tevent now names the endpoint instance that published it.
- **A subscriber handles a publisher's best-effort tevents in the order they were published, also across the publisher's restarts and handovers to new processes.** Before, a tevent the old instance still had in flight could be handled after the new instance's, and after the start-notice handler that the new instance's start ran, overwriting what the handler read with older state. Now the subscriber finishes with the old instance first: it handles the one tevent the old instance may still be delivering, or sees its connection close, or waits for it at most ten seconds, which only an old instance that stays connected and delivers nothing makes it wait. Then it runs the start-notice handlers for the new instance and handles its tevents. What the old instance delivers after that is acknowledged and dropped, as best-effort allows. Which instance is newer is decided by when each started, by the clocks of the machines they run on.
- **When a newer instance of a publisher is gone and an older one runs on, the subscriber handles the older one's tevents again, and runs its start-notice handlers for it,** as when a new process crashed and the old one goes on serving. Until the subscriber has seen the newer instance's connection end, the older one's tevents are dropped.
- **The recommended way to keep what a subscriber knows about a publisher: read it in the start-notice handler (`OnDeliveryStartedOrResumedFrom`), and apply the publisher's tevents from then on.** The delivery guarantees page says so.

## 0.28.0-alpha

- **Exactly-once endpoints join a SQL Server, PostgreSQL or MySQL domain database.** Compze dropped SQLite: it runs one writer at a time, so it could never be a fully supported persistence layer. Compze.Tessaging.Sqlite is discontinued: its last version, 0.10.29-alpha, requires this package's 0.27.5-alpha exactly, so an application on SQLite stays there.
- **Breaking: `EndpointConfiguration.ConnectionStringName` is removed.** Only SQLite's domain database read its connection string by that key, `HostedEndpoint.<name>.ConnectionString`. A server's domain database is declared by the name of its connection string, such as `PgSqlDomainDatabase("Accounts")`.

## 0.27.5-alpha

- **An endpoint whose transport stops accepting connections on a failure stops at once, as on every fatal failure: its `Stopped` task faults with that failure, so that its host sees it and can act, such as by restarting its process.** Before, the failure ended accepting unnoticed: an endpoint over TCP accepted no connection from then on, and one over named pipes accepted with one listening instance fewer for each such failure, until it was stopped, and only its stop threw the failure. An `EndpointHost` stops its other endpoints too, and its own `Stopped` task faults. A connection that its client reset before a TCP endpoint accepted it is still skipped, with a warning.
- **Requires newer minor versions of other Compze packages:** Compze.Threading.Interprocess 0.18.0-alpha (was 0.17.1-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.27.4-alpha

- **Disposing an endpoint whose stop failed throws the failure the stop ended on, together with every failure after it.** Before, a failure releasing the endpoint's resources, such as a component of its container failing to dispose, replaced the stop's failure, and the failures of the application's code on background threads, such as a throwing tevent observer's, were not thrown at all. The disposal now throws them together, the stop's first. A single failure is thrown as it is, as before.
- **An endpoint whose transport had stopped accepting connections on a failure stops its transport once, and its stop and its disposal throw that failure.** Before, disposal stopped the transport again after the endpoint's container had disposed part of it, and with Microsoft's container threw an `ObjectDisposedException` in place of the failure. Such a failure ended a TCP endpoint's accepting on Windows before 0.27.2-alpha: a connection its client reset before the endpoint accepted it.

## 0.27.3-alpha

- **Awaits through `caf()` from Compze.Threading,** where it moved from Compze.Internals.SystemCE. Code of yours that calls `caf()` needs `using Compze.Threading.Tasks;` once this upgrade brings the new Compze.Internals.SystemCE. Nothing else changed.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.19.0-internal (was 0.18.3-internal), Compze.Threading 0.17.0-alpha (was 0.16.3-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Abstractions 0.9.1-alpha (was 0.9.0-alpha), Compze.DependencyInjection 0.14.1-alpha (was 0.14.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.27.2-alpha

- **An endpoint listening over TCP goes on accepting connections past one that its client reset before the endpoint accepted it.** On Windows, accepting such a connection fails, and the endpoint stopped accepting at that failure: it served no one from then on, until it was stopped. It now logs a warning and accepts the next connection. A connection waits to be accepted while the endpoint's process is too busy to accept, and a client resets a connection when it aborts it.

## 0.27.1-alpha

- **The process locks of an endpoint's tommand runners are opened over their files,** as Compze.Threading.Interprocess now opens one. Each lock file is where it was, `lock-domain.lock` and `<endpoint id>-<store id>.lock`, so processes of this version and earlier ones still exclude each other. A holder records itself in `<lock file>.holder` beside it, where it was `<lock name>.holder`.
- **Requires newer minor versions of other Compze packages:** Compze.Threading.Interprocess 0.17.0-alpha (was 0.16.4-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.27.0-alpha

- **Compze no longer supports its HTTP transport: Compze.Tessaging.Transport.AspNetCore gets no further releases,** and its last version stays on nuget.org. Endpoints and pure clients speak named pipes, `NamedPipeEndpointTransport()`, or TCP, `TcpEndpointTransport(listenOn)`. The message that says an endpoint declares no transport names those two, and the documentation no longer mentions HTTP. Internal: the HTTP transport's client and its constants are gone, and so is its access to Compze.Tessaging's internals; what only it shared of the transport's machinery is private now.
- **The messages that say an endpoint or a pure client declares no serializer name `SystemTextJsonSerializer()`, of Compze.Serialization.SystemTextJson,** since Compze no longer supports Compze.Serialization.Newtonsoft, and so do the documentation's examples. Internal: no access to its internals for Compze.Serialization.Newtonsoft.
- **Internal: no check that what Compze's serializer writes of a tessage, a tevent or a typermedia result is valid UTF-16,** and no handling of a failure of it: System.Text.Json writes UTF-8 and replaces invalid text, so it always is. Only Newtonsoft could write a lone UTF-16 surrogate. The text of a failure that a reply carries, an exception's, is still checked. Nothing a consumer sees changes.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Abstractions 0.9.0-alpha (was 0.8.1-alpha), Compze.DependencyInjection 0.14.0-alpha (was 0.13.0-alpha), Compze.Tessaging.Abstractions 0.14.1-alpha (was 0.14.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.26.2-alpha

- An exactly-once endpoint whose domain database comes from a server's test database pool that sets the schemas up names its tables by its number in the database, from 1 in the order the endpoints are built, such as `E1_InboxTessages`, rather than by its name, and hands them to the pool as it is built: see Compze.DbPool's `TestDatabaseSchemas`. Production is unchanged.
- An endpoint whose build fails disposes the container it built. Before, a build that failed once its container was built, such as on a handler whose tessages no peer can route, left the container undisposed.

## 0.26.1-alpha

- TCP clients can connect to a `compze.tcp://host:port` endpoint by machine name. If the first IP address does not answer, the client tries the next address while the first handshake is still pending. Name lookup and all attempts share one connect timeout and need no thread-pool thread.

## 0.26.0-alpha

- Nontransactional at-least-once tommand handlers run outside the inbox transaction. A committed claim identifies each try, and its result or terminal failure tessages commit together with the original tommand’s mark. Registrations control cancellation, concurrency and retries. `FailedTessage.Retry` is nullable for terminal outcomes.
- An exactly-once endpoint can schedule a plain tevent with `IUnitOfWorkTeventPublisher.PublishAt` or `PublishAtAsync`. Its inbox publishes the tevent to the subscribers it remembers when the endpoint clock reaches the requested UTC time.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Abstractions 0.8.1-alpha (was 0.8.0-alpha or newer), Compze.Tessaging.Abstractions 0.14.0-alpha (was 0.13.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.25.2-alpha

- A forced-stop timeout now identifies the operation the endpoint was waiting for, including address retraction, connection reconciliation, outgoing delivery streams or the outbox. The diagnostic also includes thread-pool state.

## 0.25.1-alpha

- A remembered subscriber that queues while disconnected keeps best-effort tevents committed after its route retires. Since 0.5.0-alpha, when Compze began queueing for disconnected subscribers, a stopping stream could remove one of those tevents, losing it and freeing a queue slot too early. The reservation specification added in 0.25.0-alpha exposed the race.

## 0.25.0-alpha

- `EndpointBuilder.BestEffortSubscriptionNotifications.OnDeliveryStartedOrResumedFrom` registers a handler for best-effort delivery from a publisher starting or resuming after tevents may have been lost. Both endpoint tiers support the notification.
- Best-effort publication serializes once for all accepting queues and skips serialization when none accepts. A detached `PeersNotQueuedFor` subscriber misses the publication even if it returns before commit.
- Notifications require support on both endpoints. Existing version 3 peers continue serving tueries and delivering tevents over HTTP, named pipes and TCP.

## 0.24.0-alpha

- **`TypermediaClient.Connect(endpointAddress, cancellationToken)`** connects as `ConnectAsync` does, waiting on the calling thread, for synchronous code that must connect before it navigates. Over named pipes and TCP it needs no thread-pool thread, as the synchronous calls don't: it connects while every pool thread is busy, where a synchronous wait on `ConnectAsync` waited for one to be free. Over HTTP it needs one when it opens a new connection, which .NET does on the pool.

## 0.23.0-alpha

- **Breaking: a synchronous call runs only handlers registered in their synchronous form.** `Execute` of `ILocalTypermediaNavigatorSession` and `IIndependentLocalTypermediaNavigator`, `Publish` of the tevent publishers, `Send` of the tommand senders for a tommand handled within the send, and `Get` and `Post` of `IRemotableTypermediaNavigator` for a type the endpoint serves itself run the handler on the calling thread. Meeting a handler registered in its asynchronous form, one that returns a `Task`, they now throw an `InvalidOperationException` before any handler runs, naming the tessage and the asynchronous call. Before, they waited for the handler's task, which needed a free thread-pool thread, and stalled while the pool was busy. **To upgrade,** for each call that throws, register the handler in its synchronous form, or make the asynchronous call: `ExecuteAsync`, `PublishAsync`, `SendAsync`, `GetAsync` or `PostAsync`. An asynchronous call runs handlers of either form, as before.
  - A taggregate publishes its tevents with `Publish`, so every participation handler of a taggregate's tevents must be registered in its synchronous form.
  - A handler declared as a lambda that only throws, such as `(MyTevent _) => throw new InvalidOperationException()`, is registered in the asynchronous form, since C# binds it to the overload taking a `Func` that returns a `Task`. Declare such a handler as a method, and register the method: it then binds to the synchronous form.
- **`Publish` publishes exactly-once tevents,** writing their outbox rows with synchronous commands in the caller's transaction: the same rows, in the same order, as `PublishAsync`. Before, it refused them. A taggregate's exactly-once tevents are published this way, so a synchronous unit of work that adds or changes such a taggregate no longer waits for a free thread-pool thread.
- **`IUnitOfWorkTommandSender.Send` and `IIndependentTommandSender.Send`** send an exactly-once tommand synchronously, by the paths `SendAsync` takes: handled within the send when its handler is in the sending endpoint; admitted to the endpoint's own inbox, in the sender's transaction, when its handler is deferred; and written to the outbox otherwise, waiting for a receiver within the endpoint's handler-availability patience, and failing as `SendAsync` does when the patience runs out.
- **Exactly-once tevent and tommand handlers have a synchronous form:** `IExactlyOnceTeventHandlerRegistrar.ForTevent<TTevent>(Action<TTevent, IUnitOfWorkResolver>, order, transactionTimeout)`, `IExactlyOnceTommandHandlerRegistrar.ForTommand<TTommand>(Action<TTommand, IUnitOfWorkResolver>, order, transactionTimeout)`, and the forms taking up to 15 dependencies.
- **The synchronous best-effort tevent handler takes `order` and `transactionTimeout`,** as the asynchronous one does, and so does the asynchronous form that takes no cancellation token.
- **Breaking for implementers only:** the synchronous registration forms of `ITueryHandlerRegistrar`, `ITypermediaTommandHandlerRegistrar` and `IBestEffortTeventHandlerRegistrar` lost their default bodies, which registered the handler in the asynchronous form. Compze's registrars implement them.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging.Abstractions 0.13.0-alpha (was 0.12.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.22.0-alpha

- **Fixed: a start that fails once the endpoint has claimed its process lock no longer leaves the endpoint half-started.** Such as when its first discovery cannot read its registry: the start now stops the endpoint, which retracts its address, stops listening and releases its process lock, then throws the failure, or an `AggregateException` of it and the stop's failure. Before, the endpoint went on holding its process lock and listening until it was stopped or disposed. A start refused its claim, such as with `EndpointAlreadyRunningInAnotherProcessException`, acquired nothing, stops nothing, and can be tried again.
- **Breaking: `IEndpointHost.Start()` is removed.** It only blocked on `StartAsync`, holding a thread meanwhile: await `StartAsync` instead.
- **`IEndpoint.StartAsync(cancellationToken)` and `IEndpointHost.StartAsync(cancellationToken)` take a cancellation token.** Cancelling it before the start completes stops the endpoint, as `StopAsync` with a cancelled token does: its address is retracted, it stops listening, and an exactly-once endpoint releases its process lock, so that a successor can start at once. The start then throws an `OperationCanceledException`. A host's cancelled start stops every endpoint, those that had already started too. A token cancelled once the start has completed changes nothing.
  - The token reaches the endpoint's wait for an earlier start or stop, its load of the peers it remembers, the inbox's scan for the tessages it has not finished handling, and the first convergence on the registry, such as a wait for a peer's answer in discovery.
- **Breaking: `IEndpoint.AwaitReadinessAsync(readinessTypes, cancellationToken, patience)` takes a cancellation token,** before the patience, which callers pass more rarely. A call that passed the patience by position names it now: `patience: TimeSpan.FromSeconds(30)`. Cancelling ends the wait with an `OperationCanceledException`, and the endpoint goes on running.
- **`TypermediaClient.ConnectAsync(endpointAddress, cancellationToken)`** takes a cancellation token, which ends the wait for the endpoint's advertisement, such as from an endpoint that accepted the connection and never answers. A cancelled connect registers no routes, and the client can connect again.
- **`ILocalTessagingEngine.StopAsync(cancellationToken)` and `AwaitNoTessagesInFlightAsync(cancellationToken)`** take a cancellation token, which ends the wait for the observers without ending what they do. A cancelled stop leaves the engine running: it goes on publishing, and a later stop, or the container's disposal, waits for the observers.
- **`IAdministrationNavigator.GetAsync(tuery, cancellationToken)` and `PostAsync(tommand, cancellationToken)`** take a cancellation token, which reaches the inbox's database reads and the retry's turn and write. A retry cancelled before the endpoint recorded it leaves the tessage marked failed, to be retried again. One the endpoint has recorded completes, cancelled or not.
- **The strictly-local navigators take a cancellation token, and a typermedia handler can take the token of its call.**
  - Every `Execute` and `ExecuteAsync` of `IIndependentLocalTypermediaNavigator` and `ILocalTypermediaNavigatorSession` takes a `cancellationToken`, which it hands to the handler. A call whose token is already cancelled runs no handler.
  - `IIndependentLocalTypermediaNavigator` commits a tommand's unit of work only if the token is still uncancelled once the handler has returned: a cancelled call commits nothing, even when its handler ignored the token. Through `ILocalTypermediaNavigatorSession`, the caller's unit of work decides.
  - `ITypermediaTommandHandlerRegistrar.ForTommand` and `ITueryHandlerRegistrar.ForTuery` take a handler with a `CancellationToken` after its unit of work or scope. A strictly-local handler is handed its navigating caller's token; a remotable one, its remote call's token, the one `IRemoteTypermediaCall` gives.

## 0.21.2-alpha

- **Fixed: a synchronous remote call needs no thread-pool thread.** `IRemotableTypermediaNavigator.Post` and `Get`, and `NavigationSpecification.NavigateOn`, waited on their asynchronous forms, which needed a free pool thread at every step. So they stalled while the process kept its pool threads busy, such as with many synchronous units of work at once: a reply that arrived in milliseconds could be read after 100 seconds. They are synchronous throughout now, and over named pipes and TCP they complete with every pool thread blocked.
  - Over HTTP, a synchronous call needs no pool thread on an open connection. One that has to open a connection still needs one: .NET opens every HTTP/1.1 connection on the pool. Synchronous calls have HTTP connections of their own.
  - A synchronous call to a type the endpoint serves itself still waits for its handler, which runs asynchronously, on the pool.
  - Each open named-pipe or TCP connection to another endpoint has two threads of its own, which read and write it with blocking calls, for asynchronous callers too. A remote call's deadline is kept on one more thread of Tessaging's own. An endpoint's side of a connection is served as before.

## 0.21.1-alpha

- A client that meets an endpoint of another version of the transport protocol fails at once with a `TessageNotExecutedException` that names both versions and says which of the two processes to upgrade. Before, it took the endpoint for one that was not there, or its call ended as outcome unknown.
  - Over named pipes the client tells from the pipe's name, and does not connect. Over TCP it tells from what the endpoint answers its connection with, and over HTTP from the answer to its request. It does not try such an endpoint again.
  - An endpoint tells a client of another version which version it speaks, over TCP and HTTP, and logs a warning that names both and says which process to upgrade. Before, it closed such a client's TCP connection without a word.
  - An endpoint whose registry lists an endpoint of another version passes it over. When a typermedia call then finds no handler within the handler-availability patience, its `NoHandlerForTypermediaTypeException` names each endpoint passed over, both versions and which process to upgrade.
  - This is so that the next change of the protocol shows as what it is. A client of 0.19.0-alpha or earlier is unchanged: it still takes a later endpoint's pipe for one that is not there.
- **Requires newer minor versions of other Compze packages:** Compze.TypeIdentifiers 0.6.0-alpha (was 0.5.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.21.0-alpha

- **A TCP transport: `TcpEndpointTransport(listenOn)`** (`Compze.Tessaging.Transport.Tcp`), declared where an endpoint would declare `NamedPipeEndpointTransport()`. It reaches endpoints on other machines and needs no web stack, only the base runtime.
  - The endpoint listens on the one IP address the declaration names, at a port the operating system picks each time it starts, and that address and port are the address it has and announces. An address that stands for every network interface, such as `IPAddress.Any`, is refused when the endpoint is built: nothing could connect to the address the endpoint would announce.
  - **It authenticates nobody and encrypts nothing.** Whatever can connect to the address can converse with the endpoint, and whatever sits between two endpoints can read what they say. Listen only on networks where that is acceptable.
  - It speaks the named-pipe transport's wire, and shares everything with that transport but how a connection is listened for and opened: many calls on one connection, the deadline and cancellation of a remote call, and the same outcomes.
  - A call to an address where nothing listens, or where nothing answers a connect within five seconds, throws `TessageNotExecutedException`: nothing was sent.
  - A connection whose peer disappeared without closing it, such as a machine that was turned off, is ended by TCP keepalive after about ten seconds of silence. A call that was sent on it and not yet answered then throws `TessageOutcomeUnknownException`.
  - Tried between two machines, a Hyper-V host and its guest, whose only .NET is the base runtime. With the guest paused, the tuery that was on the connection failed after about ten seconds, and the next ones after five. Once the guest was back, the endpoint accepted the client's new connection 10 milliseconds after it was introduced, while it still held the one from before the pause.
  - Discovery across machines is not part of this package: `InterprocessEndpointRegistry` serves one machine. Compze.Hosting has a registry that reaches across machines, `NetworkEndpointRegistry` with its `EndpointRegistryServer`.
- **Breaking:** named pipes, TCP and HTTP use version 3 of the transport protocol. Upgrade the endpoints and clients together: a peer of version 2 is refused.
  - **A call's deadline travels as the time that remains until it, not as an instant.** The endpoint that receives a call counts that time from when the call arrives, by its own clock, so the clocks of two machines need not agree. Before, an endpoint whose clock was ahead of its caller's by more than a call's budget refused the call as expired before it ran.
  - `RemoteCallDeadline.Instant` is an instant on the clock of the machine that holds the deadline. The one a handler sees is its own machine's: later than the caller's by the time the call was on its way, which the receiving endpoint does not count, and never earlier.
  - **A client numbers the connections it opens, and an endpoint serves the newest.** A connection that replaces one the endpoint still holds is served at once. Before, it waited until the endpoint itself had found the old one gone: about ten seconds over TCP, when the endpoint's machine came back from a pause or a network cut during which the client had given the connection up.
- **A pure client can declare the TCP transport:** `TcpEndpointTransportClient()`, for `TypermediaClientBuilder.ConfigureTransport`.
- An endpoint that declares no transport protocol is told of the three declarations there are, `TcpEndpointTransport(listenOn)` among them.

## 0.20.2-alpha

- **Fixed:** failed probes of a paused best-effort delivery stream log the peer and exception at Warning. A successful probe resumes delivery in queue order.
- **Fixed:** a failure to record a failed try or mark an inbox tessage failed stops the endpoint. Its `Stopped` task reports the cause. Restart handles unhandled tessages in admission order with their committed retry history. A committed failed mark remains available for administrative retry.
- **Fixed:** an unexpected cancellation or disposal on the inbox dispatch thread stops the endpoint.
- **Fixed:** a subscriber that cannot deserialize an arriving best-effort tevent stops and its `Stopped` task reports the cause. An exactly-once inbox deserializes a tevent for its observers before admitting it, so the sender can deliver it for observation and handling once the subscriber restarts.

## 0.20.1-alpha

- **Fixed:** an endpoint whose inbox fails to register an arriving exactly-once tessage, as when its database fails, stops on a fatal failure: `IEndpoint.Stopped` faults with the cause. It used to answer its sender with a failure and run on, and the sender retried that tessage forever while everything it sent after it waited. The sender keeps the tessage and delivers it once the endpoint runs again.
- **Fixed:** a failure after the inbox saved an arriving tessage, such as deserializing a tevent for the endpoint's observers, let the tessages sent after it be handled before it. The endpoint now stops, refuses every tessage that arrives meanwhile, and its next start handles the saved tessage first.

## 0.20.0-alpha

- **Fixed:** over HTTP, a call to a machine that vanished fails within seconds rather than when its deadline runs out. A connect that nothing answers within five seconds throws `TessageNotExecutedException`. TCP keepalive ends a connection whose peer machine stops answering after about ten seconds of silence, and a call awaiting its answer on it throws `TessageOutcomeUnknownException`.

## 0.19.0-alpha

- **Breaking:** `Endpoint.StopListeningAsync()` is internal. Tests can simulate downtime through `SimulateDowntimeAsync()` in Compze.Tessaging.Hosting.Testing.
- Stopping discovery cancels peer-recording reads and writes until a durable consequence commits. Retiring a delivery stream cancels its backlog and predecessor reads; a confirmed receipt settles before handover. Testing-host disposal waits for backlog loading and the deliveries it discovers.
- Stopping the inbox interrupts its failed-tessage page read, handling claim and cancellable writes. Rolled-back attempts retain their place and retry count. A handler that completes successfully despite forced stop can still commit once. A committed mark or retry finishes its change to the handling line.
- Stopping during initial discovery interrupts the outstanding exchange. The stop attempt is bounded even while startup owns the lifecycle gate, and teardown waits for startup before releasing the process lock.
- Admitted best-effort tevent handlers receive the endpoint's forced-stop token. A sender disconnect lets them finish, and a forced receiver stop can withdraw them without reporting a handler failure.
- **Fixed:** If an HTTP peer disconnects just after TCP connect, endpoint discovery retries and the discovering endpoint keeps running.
- Cancelling an exactly-once send or publication while its outbox write is blocked rolls back the sender's unit of work. Deferred tommands sent to the endpoint itself honour cancellation during inbox admission too.
- Typed reads skip recorded inner tevent types that no longer resolve in this deployment. Untyped reads and restart notifications continue to use the stored wrapper type. A typed page read outside the owning endpoint refreshes its type catalog.
- **Fixed:** the inbox caches a deserialized tessage only after validating its identity. A failed validation leaves later tries to deserialize and validate it again. Typed administration reads apply the same check before returning an application tessage.
- **Breaking:** the inbox table gains the nullable integer column `FailedWrappedTeventTypeId`. Recreate existing inbox tables or add the column before running this version. Marks retained in place use the publisher wrapper's declared tevent type until a retry marks them again. For MySQL, also add the index on `(Status, MarkedFailedUtc, GeneratedId)`.
- `IAdministrationTeventsMayHaveBeenMissed.ReadFailedTessagesFromUtc` gives the inclusive recovery time, including the original mark time when a mark republished on restart is dropped.
- `EndpointAdministration.FailedTessageWithId(id)` and `FailedTessageWithId<TTessage>(id)` look up one current failure by ID. They answer `Option.None` if no failure matches.
- `EndpointAdministration.FailedTessagesOf<TTessage>(markedSinceUtc)` pages over matching failed tessages, including derived types. Each `FailedTessage<TTessage>.Tessage` is deserialized by the endpoint.
- Failed tessage pages now return an ordered list, oldest mark first, and `EndpointAdministration.FailedTessagesMarkedSince(utc)` starts at an inclusive UTC mark time. A retry that fails again moves to its new mark time and may be seen twice.
- A handler or tevent observation registrar captured by a callback that throws now closes as soon as the callback exits, before the engine is built.
- **Breaking:** `RegisterTessageBusHandlers` now passes `ITessageBusHandlerRegistrar`. Select `ExactlyOnceTommands`, `ExactlyOnceTevents`, or `BestEffortTevents` according to the subscribed type. Chain registrations of the same kind and start a new statement on the callback parameter to switch kinds. A broad tevent subscription can set the order and timeout for arrivals handled by the inbox. Implementations of the token-taking `IBestEffortTeventHandlerRegistrar.ForTevent` must accept the new `order` and `transactionTimeout` parameters.
- **Breaking:** `RegisterTypermediaHandlers` now passes `ITypermediaHandlerRegistrar`. Replace concrete registrar parameters with the interface. Use `handle.Tommands.ForTommand(…)` and `handle.Tueries.ForTuery(…)`. Start a new statement on `handle` when switching between them.
- **Breaking:** Deferred tommand registration takes `IDeferredTommandHandlerRegistrar`. Composed and dynamic tevent observation take `ITeventObservationRegistrar`, including for observers with two dependencies. Use these interfaces wherever a callback previously named a concrete registrar.
- When a fatal failure outlives the final join, `IEndpoint.Stopped` faults immediately with the outstanding phase
  and process-lock status. Stopping continues until the work ends.
- **Breaking:** the result type of a typermedia tuery or tommand must satisfy `where TResult : class`. Value types are refused at compile time. Nullable analysis warns on nullable reference types.
- **Breaking:** tueries and result-bearing tommands must return a non-null result. A remote handler returning null fails with `TessageHandlerFailedException` and its tommand rolls back. Navigators and the tessage bus reject a null tessage with `ArgumentNullException`.
- A typermedia tuery or tommand that declares a base class as its result writes the concrete case's mapped `$type`, so callers receive that case with its data.
- A failed writer join retains the process lock until exit. A stop that exceeds its final join logs the phase
  at Critical. A retired delivery connection that takes over five seconds reports a fatal failure while its join continues.
- The inbox recognizes an already-committed handling from the failed-try update and advances immediately.
- **Changed:** `IEndpoint.StopAsync` gives the whole endpoint 30 seconds to drain. Forced stop cancels handlers
  and allows five more seconds before reporting a timeout. The endpoint container and a held process lock follow
  actual completion. The inbox preserves failed-try history and handling order across a forced stop.
- **Fixed:** a typermedia tommand prepares its result before commit. A result that cannot be serialized or
  encoded rolls back and reports a handler failure. An unmapped or unreadable request reports a pre-execution refusal.
- **Fixed:** an unencodable best-effort tevent fails the publish with `InvalidDataException` and aborts its transaction
  before reserving any subscriber queue slots.
  A partial stop closes and drains loopback before container disposal.
- **Fixed:** the outbox checks that a serialized tessage can be encoded in UTF-8 before committing it and delivers
  the saved representation. An encoding failure in a pipe request or reply is reported to its caller.
- **Fixed:** a graceful stop keeps loopback available while inbox handlers and tevent observers drain, and
  releases pending transport writes without depending on the peer to read them.
- **Breaking:** the six remotable navigator methods and their navigation entry points take optional caller
  cancellation and an absolute deadline. Rebuild consumers and update navigator implementations. The default is
  five minutes for the whole navigation. Handlers can resolve `IRemoteTypermediaCall` to observe both.
  Caller cancellation throws `RemoteCallCanceledException` with the original token and whether execution was possible.
- **Breaking:** named pipes and HTTP use version 2 of the transport protocol. Upgrade the endpoints and clients together.
  A named-pipe client now shares one connection for concurrent calls to a peer, and waits for capacity under load.
- **Breaking:** catch `TessageNotExecutedException` when repeating an attempt is safe, `EndpointStoppingBeforeExecutionException`
  for a stopping refusal, `TessageHandlerFailedException` for a confirmed handler failure, or `TessageOutcomeUnknownException`
  when the call may have executed. These replace `PeerUnreachableException` and `TessageDispatchingFailedException`.
- Typermedia, best-effort, exactly-once and deferred handlers can take up to 15 resolved dependencies after the tessage. Typermedia and best-effort handlers support synchronous and asynchronous delegates, including synchronous handlers that take the resolver directly. Exactly-once and deferred handlers take asynchronous delegates.
- **Fixed:** stopping an endpoint interrupts a pending discovery exchange with an unresponsive peer.
- **Fixed stopping a disposed endpoint.** `IEndpoint.StopAsync` now returns the original stopping outcome after disposal. Calling `StartAsync` or `AwaitReadinessAsync` on a disposed endpoint throws `ObjectDisposedException` identifying the endpoint.
- Pure clients can select `NamedPipeEndpointTransportClient()`.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.8.0-alpha (was 0.7.0-alpha), Compze.Internals.SystemCE 0.18.0-internal (was 0.17.0-internal), Compze.Threading 0.16.0-alpha (was 0.15.0-alpha), Compze.TypeIdentifiers 0.5.0-alpha (was 0.4.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging.Abstractions 0.12.0-alpha (was 0.11.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.18.0-alpha

- **Fixed: disposing an exactly-once endpoint's inbox a second time could throw `ObjectDisposedException`.** Repeated disposal now leaves the stopped inbox alone.
- **Fixed: a pure Typermedia client can connect to an endpoint when it declares only its own type mappings.** With only its Typermedia serializer configured, `TypermediaClient.ConnectAsync` failed because the discovery transport had not registered the type mapping for `EndpointInformationQuery`.
- **The fatal failure of an endpoint that receives a tevent of a type it doesn't map names the type, and the name and version of each assembly its parts are declared in, as the publisher has them,** where it gave only the type's id. Every tessage an endpoint sends carries them, over both transports, so an endpoint of this version and one of an earlier version can't converse.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.7.0-alpha (was 0.6.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.17.0-alpha

- **`EndpointId` carries a `TypeConverter`, to and from the text of its `Guid`,** so what reads types through `TypeDescriptor` reads one from that text, such as Newtonsoft reading a dictionary keyed by ids, or ASP.NET Core binding a route value.
- **An endpoint, and a pure client, need no longer map the types that the endpoints they converse with handle and subscribe to.** An advertised type it doesn't map gets no route, where connecting to that endpoint failed: none can match what it sends or publishes. An endpoint must still map the types it sends, handles and subscribes to, and the type-closure of each tevent it publishes: see the next entry.
- **Publishing a tevent to other endpoints throws unless the endpoint maps the tevent's type-closure: every type in its type hierarchy,** its interfaces' type arguments included, naming the type and the assembly to declare: another endpoint may subscribe through any of them, and a subscription the publisher couldn't resolve would silently miss the tevent. A taggregate's wrapper tevent interface, such as `IAccountTevent<T>`, must now be mapped too, with `MapOpenGeneric`, by the assembly that declares it. A tevent type whose interfaces have a contravariant type parameter can't be published to other endpoints.
- **An endpoint that receives a tevent of a type it doesn't map stops on it, as a fatal failure,** where it answered its publisher with a failure and ran on, and an exactly-once publisher retried for good, holding back every later tevent to it. Such a tevent comes from an endpoint running a newer version of a contract assembly that has the type. Only the endpoint that owns a contract assembly may run a newer version, which only adds; upgrade the endpoints that subscribe through a supertype before it publishes a new tevent type. An exactly-once tevent waits in its publisher's outbox until the endpoint runs a version that has the type.
- **`EndpointId` is sealed, and no longer an `EntityId`:** Compze's three id types are unrelated, so an `EndpointId` equals only another `EndpointId` of the same value. It carries a System.Text.Json converter of its own, which writes it as its `Guid`'s string, as before.
- **An endpoint stops itself, at once, on a fatal failure in its own machinery, and `IEndpoint.Stopped` tells the application.** A fatal failure is one the endpoint can't go on from: its process lock lost under it, a peer answering discovery with this endpoint's own identity, a tevent arriving of a type this endpoint doesn't map, or a background loop or task of Compze's ending on an exception nothing in it expects. Before, the endpoint logged it and ran on without what had failed: a peer it couldn't remember never got the tevents it published, and after losing its process lock it went on handling tessages while another process might claim the endpoint. Now it stops as `StopAsync` with a token already cancelled does: its inbox handles nothing more, and an exactly-once endpoint releases its process lock. `Stopped`, a task that completes when the endpoint has stopped, faults with the failure, and `StopAsync` and disposal throw it. What happens to the process is the application's to decide. A handler's or an observer's failure is not a fatal failure. A class of a consumer's own that implements `IEndpoint` must implement `Stopped`.
- **Fixed: a dynamic observer's call that was running when its observation was disposed, such as by the observer itself, wasn't waited for** by `ILocalTessagingEngine.AwaitNoTessagesInFlightAsync`, `ILocalTessagingEngine.StopAsync` and an endpoint's stop. So a stop could return, and the container be disposed, while that call still ran in a scope of it, and an endpoint released its process lock before the call's work was done. Now they wait for it, as for any other observer's call.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.6.0-alpha (was 0.5.2-alpha), Compze.TypeIdentifiers 0.4.0-alpha (was 0.3.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DependencyInjection 0.13.0-alpha (was 0.12.0-alpha), Compze.Tessaging.Abstractions 0.11.0-alpha (was 0.10.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.16.0-alpha

- **An endpoint stops itself, at once, on a fatal failure in its own machinery, and `IEndpoint.Stopped` tells the application.** A fatal failure is one the endpoint can't go on from: its process lock lost under it, a peer answering discovery with this endpoint's own identity, a peer whose advertisement names a type this endpoint can't map, or a background loop or task of Compze's ending on an exception nothing in it expects. Before, the endpoint logged it and ran on without what had failed: a peer it couldn't remember never got the tevents it published, and after losing its process lock it went on handling tessages while another process might claim the endpoint. Now it stops as `StopAsync` with a token already cancelled does: its inbox handles nothing more, and an exactly-once endpoint releases its process lock. `Stopped`, a task that completes when the endpoint has stopped, faults with the failure, and `StopAsync` and disposal throw it. What happens to the process is the application's to decide. A handler's or an observer's failure is not a fatal failure. A class of a consumer's own that implements `IEndpoint` must implement `Stopped`.
- **`IEndpointHost.Stopped`: completes when every endpoint the host started has stopped,** and faults with what each endpoint that failed failed with. When one of them stops on a failure, the host stops the others. A class of a consumer's own that implements `IEndpointHost` must implement it.
- **`IEndpoint.StopAsync` called again throws again what stopping threw,** such as the fatal failure that stopped the endpoint, where it did nothing.
- **Only a peer's absence, or a failure the peer answers with, is retried** when connecting to a peer, delivering to it, or probing whether it is back: a `PeerUnreachableException` or a `TessageDispatchingFailedException`. Any other exception is this endpoint's own failure, and fatal. Before, every exception was retried, an exactly-once delivery forever, so a failure of the endpoint's own, such as of its storage, was only ever logged.
- **`PeerUnreachableException`: an exchange with another endpoint failed on the wire, before its answer came back,** because nothing listens at its address, the connection broke, or no answer came in time. Whether the endpoint got the tessage is unknown. A typermedia call to an endpoint that isn't there throws it, with the transport's own failure inside, where the named-pipe transport threw `TessageDispatchingFailedException` when its connect timed out and an `IOException` when its pipe broke, and the HTTP transport threw `HttpRequestException`, or `TaskCanceledException` on a timeout.
- **A failure to record that a delivered tessage was received, or that a delivery failed, is a fatal failure,** where it was logged and delivery went on.
- **`NavigationSpecification.Post(tommand)` is public,** both overloads, beside `NavigationSpecification.Get(tuery)`: a navigation that starts at a tommand no longer has to start from the `tommand.Post()` extension.
- **A navigation specification whose last step posts a tommand that returns nothing navigates asynchronously too,** with the new `navigator.NavigateAsync(specification)`, and `navigator.Navigate(specification)` beside it. Its `NavigateOnAsync` is internal, as the generic specification's is, so a `NavigationSpecification` can no longer be subclassed outside Compze.
- **The navigator parameters of `NavigateOn`, `PostOn` and `GetOn` are named `navigator`,** where they were `busSession` and `bus`.
- **`IRemoteTypermediaNavigator` is `IRemotableTypermediaNavigator`:** it navigates remotable typermedia wherever it is served, its own endpoint's included (below), so "remote" told less than the truth.
- **An endpoint's remotable navigator executes the remotable tueries and at-most-once typermedia tommands that the endpoint serves itself,** where it waited out its handler-availability patience for another endpoint to serve them, then threw `NoHandlerForTypermediaTypeException`. It executes them as another endpoint would, only without the wire: serialized, through the endpoint's own transport request handling, in a scope or unit of work of their own, so the caller gets copies of what the handler returned, and a handler's exception as `TessageDispatchingFailedException`. A type the endpoint serves itself is executed there even when another endpoint serves it too. So a remotable API behaves the same wherever it is served, and moving it to another endpoint changes nothing for the code that navigates it.
- **`TessageDispatchingFailedException`'s message says "Dispatching tessage failed:" before what failed,** where it said "Remote exception:", which the loopback and the transport's own failures made untrue. Its constructor's parameter is named `details`, where it was `remoteExceptionAsString`. The handler's exception in it is labelled "Exception:", where it said "Exception Tessage:".
- **An at-most-once typermedia tommand whose unit of work fails after its handler returned is no longer run again.** Its handler is still run again when it throws, up to five times in all. A failure after it returned comes from the commit, or after it, and a commit the database made can still fail at the receiver, such as when the connection drops before the acknowledgment: running the handler again then committed its effects a second time. Now such a post fails, and the caller can't tell whether the tommand's effects committed.
- **Administration: every endpoint's container has an `ITessagingAdministration`, whose `ThisEndpoint` lists the tessages the endpoint's inbox marked failed and retries them,** in the endpoint's own process. It is an `IAdministrationNavigator`: `ThisEndpoint.GetAsync(EndpointAdministration.FailedTessages)` answers a `FailedTessagesPage` of at most 100, whose `Next` is the tuery of the next page. Each `FailedTessage` tells its sender, its type's name, its body, how many of its tries failed and for how long, when it was marked failed, and what its last try failed with, and holds `Retry`, the tommand that retries it: `ThisEndpoint.PostAsync(failed.Retry)`. A retried tessage is handled as one just received, out of its sender's order, its retry policy starting over; posting a retry for a tessage no longer marked failed does nothing. A best-effort endpoint lists none. The administration API's tueries and tommands are only for `IAdministrationNavigator`, and the application's `IRemoteTypermediaNavigator` doesn't take them. See the page on administering endpoints.
- **Administration tevents: an endpoint tells observers it declares of each failed try of a tessage's handling (`ITessageTryFailed`) and of each tessage its inbox marks failed (`ITessageMarkedFailed`),** each also typed by the tessage (`ITessageTryFailed<TTessage>`, `ITessageMarkedFailed<TTessage>`). Declared with `EndpointBuilder.ObserveAdministrationTevents(...)` or by overriding `EndpointDeclaration.ObserveAdministrationTevents(IAdministrationTeventObservationRegistrar)`. Publishing one never slows the handling it tells of: each observer has a bounded queue of its own, and what doesn't fit is dropped and told as `IAdministrationTeventsMayHaveBeenMissed`. Each call gets a fresh scope with no transaction, and a throwing observer is reported through the background-exception reporter. A mark is told again after each start of the endpoint, for each tessage still marked failed, so an observer must be safe to hear of a mark more than once. They are not application tevents, and `ObserveTevents` doesn't see them: a failed try's unit of work rolled back.
- **The inbox's logs of a failed try and of a mark say who sent the tessage and how many of its tries have failed.**
- **Fixed: the testing host's wait for its endpoints to be at rest timed out when a sender delivered again a tessage its receiver had handled,** as when a host was disposed before the sender marked the tessage as received, and a host over the same databases started. The wait counted a tessage sent as in flight until the receiver handled it, and a receiver acknowledges such a redelivery as a duplicate and handles nothing. Now each side answers for what it holds: an exactly-once tessage is in flight while its sender's delivery stream holds it, until the sender marks it as received, and while an endpoint's inbox is to handle it. So the wait now also waits for each sender to mark what it sent as received, and for the tessages an endpoint's recovery scan takes up at its start.
- **Works with the database packages of this release, such as Compze.Tessaging.Sqlite 0.8.0-alpha, and not with earlier ones:** their inbox records when a tessage was marked failed, and answers the sender and the count of failed tries of an unhandled tessage. Their changelogs say how to bring an existing database's inbox table along.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.Logging 0.9.0-alpha (was 0.8.1-alpha), Compze.Internals.SystemCE 0.17.0-internal (was 0.16.0-internal), Compze.Threading 0.15.0-alpha (was 0.14.1-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DependencyInjection 0.12.0-alpha (was 0.11.1-alpha), Compze.Tessaging.Abstractions 0.10.0-alpha (was 0.9.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.15.2-alpha

- **Internal: an endpoint goes on on the thread pool after a handler through `caf()`,** which now resumes on the thread pool in Compze.Internals.SystemCE 0.16.0-internal, instead of through a hop of the endpoint's own. This version requires that SystemCE, so the fix of 0.15.1-alpha holds whatever SystemCE a consumer has.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.16.0-internal (was 0.15.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DependencyInjection 0.11.1-alpha (was 0.11.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.15.1-alpha

- **Fixed: what an endpoint does after a handler goes on on the thread pool, not on the thread that completed the handler's task.** A handler that awaited work on a thread of its own completed its task on that thread, and the endpoint went on there: with the next handler, the commit of the handling's unit of work, and the inbox's marking the tessage handled. When the thread ended, Windows cancelled the database I/O it had begun (a `SocketException`, 995), the handling rolled back, and the inbox tried the tessage again, so the handler ran twice.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.Logging 0.8.0-alpha (was 0.7.0-alpha), Compze.Internals.SystemCE 0.15.0-internal (was 0.14.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.15.0-alpha

- **Deferred tommand handlers: an exactly-once endpoint's tommand handler that never runs in its sender's unit of work.** Declared with `ExactlyOnceEndpointBuilder.RegisterDeferredTessageBusHandlers(...)`, through a `DeferredTessageBusHandlerRegistrar`, or by overriding `ExactlyOnceEndpointDeclaration.RegisterDeferredTommandHandlers(IDeferredTommandHandlerRegistrar)`, with `ForTommand`, whose handler takes the inbox's stopping token or none. A tommand the endpoint sends such a handler is stored in the endpoint's own inbox within the sender's transaction, and handled in a unit of work of its own once the sender has committed: exactly once, what the endpoint sends itself in the order the senders committed, and tried again while it fails, as the endpoint's `RetryPolicy` says, without the sender waiting for it or seeing it fail. So work of several durable steps runs on one endpoint, each step's handler sending the next step to the endpoint itself, across crashes and restarts. A tommand another endpoint sends reaches a deferred handler as it reaches any. A tommand type has one handler, deferred or not. Sending to a deferred handler is refused before the endpoint has started, and once its stop has ended; one sent while the endpoint stops is handled when it next starts.
- **A handler's registration chooses whether its tessages keep their place in the order its exactly-once endpoint's inbox handles tessages in: `HandlingOrder`.** `ForTommand` and `ForTevent` on `TessageBusHandlerRegistrar`, `IExactlyOnceTommandHandlerRegistrar` and `IExactlyOnceTeventHandlerRegistrar`, and `ForTommand` on `DeferredTessageBusHandlerRegistrar` and `IDeferredTommandHandlerRegistrar`, take an `order`. `HandlingOrder.AsAdmitted`, the default, is the order as before: one at a time, in the order the inbox admitted them, so that one that keeps failing holds up those behind it. With `HandlingOrder.None`, the inbox handles such a tessage as soon as it has capacity, up to 20 at once, at the same time as any other: one that keeps failing holds up nothing, and its handler runs at the same time as the endpoint's other handlers. A tevent gives up its place only when every handler it runs gives it up. It applies where the inbox handles the tessage: one sent or published by another endpoint, and one a deferred handler handles. On SQLite, whose one writer takes one transaction at a time, handlings still take turns, each from its claim of the tessage to its commit: a tessage that gives up its place is handled while another waits to be tried again. The convenience forms that resolve a handler's dependencies keep the default. A class of a consumer's own that implements one of the three registrar interfaces must take the `order` in its token-taking form.
- **A handler's registration chooses how long the inbox's handling transaction may run before it times out: `transactionTimeout`,** on the verbs that take an `order`. Null keeps the 45-second default, the one every unit of work has. So a long step, such as one that waits a minute for a git worktree's removal, runs as an ordinary handler in a transaction of its own. It is at most `TransactionManager.MaximumTimeout`, 10 minutes unless the process raises it: a longer one, which .NET would silently shorten, explodes at registration, as one not longer than zero does. A tevent's handling gets the longest timeout of its handlers', the default counting for a handler that chose none. It applies where the inbox handles the tessage: a handler that runs in its sender's or publisher's unit of work runs within that one's timeout. A handling whose transaction times out rolls back, and counts as a failed try. A long transaction holds its connection and its locks for as long as it runs: on SQLite the one writer, which every other write waits for. Compze.Teventive.MemoryImageStateStore's 30-second waits, for a taggregate another unit of work holds for update and for a reload, don't follow it: a long handler takes its taggregates for update last. A class of a consumer's own that implements one of the three registrar interfaces must take the `transactionTimeout` in its token-taking form.
- **A handling's transaction timeout holds even where .NET 11.0.0 loses a transaction's own.** .NET can lose a transaction's timeout when threads start transactions with new timeouts at the same moment ([dotnet/runtime#136986](https://github.com/dotnet/runtime/issues/136986)), and the transaction then runs on past it and commits. The inbox's handling transaction has a timer of its own that rolls it back at its timeout, as .NET's would, whether its handlers chose the timeout or keep the 45-second default.
- **An exactly-once endpoint's stop waits, for up to 30 seconds, for the units of work sending a tommand to the endpoint itself to end, before it releases its process lock.** None of them commits once the endpoint's next process may run.
- **Works with the database packages of this release, such as Compze.Tessaging.Sqlite 0.6.0-alpha, and not with earlier ones:** their inbox admits what an endpoint sends itself.
- **An exactly-once endpoint's stop can let go at once: `IEndpoint.StopAsync(CancellationToken cancellationToken = default)`.** Without a token it stops as before: its inbox handles what it has received, for up to 30 seconds. Cancelling the token ends that, in whichever phase the stop then is, as for a process handing the endpoint over to its next one: the inbox handles nothing more, and the handlers of the tessages still being tried are cancelled, through the token they were handed, and roll back. Those tessages, and the ones behind them, are neither handled nor marked failed: the endpoint's next start handles them, in their order. A try that fails once the inbox's handling has stopped doesn't count toward the endpoint's retry policy. A class of a consumer's own that implements `IEndpoint` must take the token.
- **TessageBus handlers can take a `CancellationToken`, after the unit of work:** `ForTommand` and `ForTevent` on `TessageBusHandlerRegistrar`, `IExactlyOnceTommandHandlerRegistrar`, `IExactlyOnceTeventHandlerRegistrar` and `IBestEffortTeventHandlerRegistrar` take a `Func<TTessage, IUnitOfWorkResolver, CancellationToken, Task>`. The handler is handed the token of the execution it serves: for a tessage the endpoint's inbox handles, its stopping token, cancelled when the endpoint's stop no longer waits for its inbox; for a handler run within a send or a publish, the token given to `SendAsync` or `PublishAsync`; for a best-effort arrival, a token never cancelled. The handlers without a token are registered as before. The token-taking form is the one abstract member of each of the three registrar interfaces, and the form without it a default method: a class of a consumer's own that implements one must implement the token-taking form.
- **The token given to `IUnitOfWorkTommandSender.SendAsync` also ends the wait for a receiver to bind a tommand to,** where the send waited out the endpoint's handler-availability patience.
- **`TessageHandlerRoster.GetTeventHandlers` and `GetVoidTommandHandler` return handlers that take the token too.**
- **A testing host's at-rest wait no longer times out on a tessage whose receiver's next process handled it before its sender's next process redelivered it:** the receiver acknowledged the redelivery as a duplicate, and the wait counted it as undelivered for ever. Seen when a specification stops a receiver with a cancelled token while it handles a tessage, then starts both endpoints again.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.14.0-internal (was 0.13.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DependencyInjection 0.11.0-alpha (was 0.10.0-alpha or newer), Compze.Tessaging.Abstractions 0.9.0-alpha (was 0.8.0-alpha or newer). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.14.0-alpha

- **An exactly-once tessage whose handling fails is retried for 5 minutes of failing, with a growing delay, where it was tried five times at once and then given up on:** a few tries at once, then a delay that grows from a second to a minute. Since the endpoint handles its exactly-once tessages one at a time, in order, the tessages behind it wait meanwhile. When its handling has failed for 5 minutes it is marked failed, as it was after the five tries, and the endpoint goes on with the next. So a failure that outlasts a few milliseconds, such as a database failover or a dependency that is down for a minute, no longer costs the tessage. The time counts while the endpoint runs and can reach its database, and carries across restarts: an endpoint's next process goes on from what the previous one recorded. Marking a tessage failed is logged as an Error, where giving up was a Warning.
- **When an exactly-once endpoint gives up retrying is declared on it: its `RetryPolicy`,** `RetryPolicy.GiveUpAfter(TimeSpan maxTimeToRetry)`, or `RetryPolicy.RetryForever`, which never gives up on a tessage and keeps the order whatever it costs the tessages behind it. Declared with `ExactlyOnceEndpointBuilder.RetryPolicy(...)` or by overriding `ExactlyOnceEndpointDeclaration.RetryPolicy`; an endpoint that declares nothing gives up after 5 minutes. Giving up marks the tessage failed, and `RetryPolicy.GiveUpAfter(TimeSpan.Zero)` gives up at its first failure.
- **An exactly-once endpoint that can't reach its own database keeps the tessage it is handling in its place:** the tessage waits and is tried again, and neither the tries nor the wait count toward its retries, since it is the endpoint that is failing. Until now, when recording a failed try failed, the endpoint forgot the tessage, went on with the tessages behind it, and handled it only after a restart, after them: out of order.
- **Stopping an exactly-once endpoint doesn't wait for a tessage that waits to be tried again:** the wait ends, and the tessage and those behind it are left for the recovery scan at the endpoint's next start, which handles them in order. The endpoint handles nothing after its inbox drain, before it releases its process lock.
- **A tessage whose handler fails to deserialize it is retried and marked failed like any other failing handling,** where the endpoint forgot it until its next start.
- **In a testing host, a specification whose exactly-once handler keeps failing now waits for the endpoint's retry policy to give up:** with the default, its at-rest wait times out after 10 seconds, and its message shows each tessage being retried with the failure of its last try. A specification that expects a handler to fail, and the failure to be reported when the host is disposed, declares `RetryPolicy.GiveUpAfter(TimeSpan.Zero)` on the endpoint.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.13.0-internal (was 0.12.1-internal), Compze.Tessaging.Abstractions 0.8.0-alpha (was 0.7.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.13.0-alpha

- **`ExecuteAsync` beside each `Execute`, on `IIndependentLocalTypermediaNavigator` and `ILocalTypermediaNavigatorSession`,** for callers that are asynchronous themselves, such as an ASP.NET Core route or an asynchronous handler. Its semantics are `Execute`'s: the independent navigator's tommand is a unit of work of its own, committed before the task completes, and the session's executes within the caller's unit of work, whose transaction flows across the handler's awaits. While the handler awaits, it holds no thread, where `Execute` holds the caller's thread until the handler has finished. What the handler does synchronously, and a tommand's commit, still run on the thread they are on. With it there, the analyzers CA1849 and VSTHRD103 flag a call of `Execute` in asynchronous code. A class of a consumer's own that implements either interface must implement the three new methods.

## 0.12.1-alpha

- **An endpoint refused because another process runs it names what the holder holds its process lock for, which process, on which machine, and since when:** `EndpointAlreadyRunningInAnotherProcessException`'s message says "held for running the endpoint Orders, by process 4242 (Orders.Host) on SERVER7, since 2026-11-26 10:15:00 +01:00", where it said "held by process 4242 on SERVER7". The process lock is one of the domain database's process locks, from Compze.Sql.MicrosoftSql and its siblings.

## 0.12.0-alpha

- **`EndpointId` loses its parameterless constructor, which made a new random id: `EndpointId.New()` makes one now.** System.Text.Json writes and reads an `EndpointId` as its `Guid` string, with the `EntityIdJsonConverter` of Compze.Abstractions, which `EndpointId` carries. Its constructor's parameter is named `value`, where it was `id`. Endpoint discovery's wire format is unchanged.
- **Built against `TessageId.New()` of Compze.Tessaging.Abstractions, which replaces `TessageId`'s parameterless constructor:** the released version calls the constructor, which the new Compze.Tessaging.Abstractions no longer has, and would fail beside it with a `MissingMethodException`.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.5.0-alpha (was 0.4.1-alpha), Compze.Internals.SystemCE 0.12.0-internal (was 0.10.0-internal), Compze.Tessaging.Abstractions 0.7.0-alpha (was 0.6.0-alpha), Compze.Threading 0.14.0-alpha (was 0.13.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.11.0-alpha

- **`TessageDispatchingFailedException`'s message says "Remote exception:" before the remote handler's exception,** where it said "Remote exception tessage:".
- **A tevent runs its handlers in the order they were registered, whatever types they subscribe to, and that order is now a guarantee:** a handler may depend on what the handlers registered before it did. The engine grouped the handlers by the type they subscribe to, so registering a handler for `IUserTevent`, then one for `IUserRegistered`, then another for `IUserTevent`, ran the third before the second, where Compze.Teventive's introduction promised the order of registration.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.10.0-internal (was 0.9.0-internal), Compze.Threading 0.13.0-alpha (was 0.12.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.10.0-alpha

- **Dynamic observers: `IDynamicTeventObservers.ObserveTevents(observe => ...)`,** tevent observers that come and go while the application runs, resolved from the container in a plain container's composition and an endpoint's alike. It takes the same `TeventObservationRegistrar` as `ObserveTevents` at composition, and its observers observe as composed ones, those declared at composition, do, from when it returns until the `IDisposable` it returns is disposed: such as for a view that shows what the tevents change. Disposing drops what is queued and not yet started, doesn't wait for a call already running, and is safe from inside the observer's own call. Observation only: there is no dynamic participation. In a plain container it may observe any tevent type; in an endpoint, what it may observe is subscribed to with `SubscribeForDynamicObservers<TTevent>()`, below.
- **An endpoint subscribes to tevents for its dynamic observers: `endpoint.SubscribeForDynamicObservers<TTevent>()`,** on `EndpointBuilder`, and in an endpoint declaration's tier `Declare` override. The endpoint asks its peers for the subscribed types, subtypes included, from its start, as it does for a composed observer, so a dynamic observer observes the subscribed tevents that arrive from other endpoints from the moment it is created, with no round trip: one created before a trigger can't miss a tevent published right after it. In an endpoint, a dynamic observer's types must each be compatible with a type subscribed to for them, even for tevents only the endpoint's own process publishes, or `ObserveTevents` throws, naming the type and the subscription; a plain container has no other endpoints and subscribes nothing. A subscribed tevent that arrives while no dynamic observer observes it is dropped. The subscription registers no observer itself.
- **An observer of each unit of work's tevents: `ForTeventsOfEachUnitOfWork<TTevent>(tevents => ...)`** on `TeventObservationRegistrar` and `ITeventObservationRegistrar`, for composed and dynamic observers alike. It is called once for each committed unit of work that published tevents compatible with `TTevent`, with them as one list in publish order, never with an empty list: for a reaction that is costly for each call, such as a view refreshing. A tevent that arrives from another endpoint, or is published through `IIndependentTeventPublisher`, comes as a list of its own.
- **`ILocalTessagingEngine.AwaitNoTessagesInFlightAsync()` waits for the observers and leaves the engine running:** it waits, holding no thread, until no tessage is in flight in the engine: until every tevent committed so far has been observed, including what the observers publish meanwhile, as `StopAsync()` does, but the engine goes on publishing. For a specification that asserts on what an observer did, and goes on, or for an application's batch step or tool that waits until the observers have caught up before it reports, exports or backs up. No tessage is in flight only while nothing else publishes, so it is for code that controls what runs. It waits at most 30 seconds for each observer's queue, and throws when one hasn't emptied by then.
- **An exactly-once handler runs in a unit of work begun by `ExecuteUnitOfWorkAsync`:** the same scope and transaction as before, now recorded, so what the handler's work finds from the transaction alone finds it. Compze.Teventive's `ITaggregateStoreUpdater`, for one, works in an exactly-once handler.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.10.0-alpha (was 0.9.0-alpha), Compze.Internals.SystemCE 0.9.0-internal (was 0.8.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.9.0-alpha

- **Targets .NET 11 (`net11.0`) instead of .NET 10, and is compiled with runtime async:** the runtime, instead of state machines the compiler generates, suspends and resumes its async methods, so live stack traces show the real call chain. An application that uses this version must target .NET 11.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.4.0-alpha (was 0.3.0-alpha), Compze.DependencyInjection 0.9.0-alpha (was 0.8.0-alpha), Compze.Internals.Logging 0.7.0-alpha (was 0.6.0-alpha), Compze.Internals.SystemCE 0.8.0-internal (was 0.7.0-internal), Compze.Tessaging.Abstractions 0.6.0-alpha (was 0.5.0-alpha), Compze.Threading 0.12.0-alpha (was 0.11.0-alpha), Compze.TypeIdentifiers 0.3.0-alpha (was 0.2.0-alpha), Compze.TypeIdentifiers.DependencyInjection 0.2.0-alpha (was 0.1.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.8.0-alpha

- **A plain container's LocalTessagingEngine can be stopped before the container is disposed.** `ILocalTessagingEngine`, resolved from the container, has `StopAsync()`. It waits, holding no thread, until every tevent committed so far has been observed, including what the observers publish meanwhile. It disposes nothing, and from then on the engine refuses to publish tevents, since no observer would observe them.
  - Until now the container's disposal was what finished the observers' work: disposal waited for the observers. A container that disposes through an asynchronous disposal, as the Microsoft adapter's does, could then go on disposing its other components on a thread-pool thread, instead of the thread that disposed the container.
  - Stop the engine first, and disposing the container waits for nothing.
  - An endpoint composition has no `ILocalTessagingEngine`: the endpoint's own `StopAsync` stops its engine.

## 0.7.0-alpha

- **An endpoint's stop drains its inbox without holding a thread.** The drain waited, for up to 30 seconds, for every received tessage to be handled, blocking a thread-pool thread at every endpoint stop. It now awaits the inbox's async condition wait.
- **Disposing an endpoint's inbox awaits its dispatch thread's end** instead of joining it for up to 5 seconds on the thread that disposes the container.
- **Tevent observers can be async.** `ITeventObservationRegistrar` gains `ForTevent<TTevent>(Func<TTevent, IScopeResolver, Task>)` beside the synchronous form, and async versions of the convenience overloads: `Func<TTevent, Task>` and `Func<TTevent, TDependency1, Task>`, plus the two-dependency form on `TeventObservationRegistrar`, as the handler registrars have. While an async observer awaits, its queue holds no thread, and takes its next tevent only once the observer's task completes, so each observer still sees its tevents one at a time, in order. Until now an observer could only be synchronous, so one that waited, on I/O for instance, held the thread its queue ran on for as long as it waited. Breaking only for code that implements `ITeventObservationRegistrar` itself.

## 0.6.4-alpha

- **Stopping an endpoint, or dropping the connection to a peer that left, holds no thread while the connection's send loops wind down.** Each loop was joined for up to 5 seconds, on a thread-pool thread, while holding the router's lock, so every lookup the router serves waited too. Now the loops are told to stop under the lock and awaited outside it. Replacing the connection to a peer that restarted at a new address still waits under the lock, deliberately: there the old loops must end before the new connection loads its backlog.
- **An endpoint's stop drains its observation queues without holding a thread** while the observers finish.
- The testing host's wait for its endpoints to be at rest holds no thread. It is internal to Compze.Tessaging and Compze.Tessaging.Hosting.Testing, and Compze.Tessaging.Hosting.Testing 0.5.0-alpha calls the synchronous wait this version replaces, so a composition using the testing host upgrades both together, to Compze.Tessaging.Hosting.Testing 0.5.1-alpha.

## 0.6.3-alpha

- **A send waiting for a handler holds no thread.** A send that waits, within its endpoint's handler-availability patience, for a handler to be connected parked a dedicated thread for as long as it waited. It now waits with Compze.Threading's `TryAwaitAsync`, which holds none, so many waiting sends no longer cost a thread each.
- A named-pipe connection's timeout describes the thread pool's state with Compze.Internals.SystemCE's `ThreadPoolCE.DescribeState()`, which also names the minimum worker threads, the completed work items and the processor count.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.Logging 0.6.0-alpha (was 0.5.0-alpha), Compze.Internals.SystemCE 0.7.0-internal (was 0.6.0-internal), Compze.Threading 0.11.0-alpha (was 0.10.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.6.2-alpha

- **An endpoint no longer holds a thread-pool thread for its whole life.** The router's reconciliation loop waited for its registry's membership to change - up to a second at a time, pass after pass - on a thread-pool thread: one per endpoint, held almost permanently. The pool keeps about one thread per processor, so a few endpoints in one process on a small machine left almost no thread for anything else, and async work waited seconds for one; on a 4-processor machine, a peer advertisement recording timed out after 10 seconds. The wait now runs on a thread of its own.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.6.0-internal (was 0.5.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.6.1-alpha

- **An endpoint logs its disposal at Info, like its other lifecycle steps.** It logged starting, announcing, sending, stopping, retracting, stopping sending and stopping listening at Info, but disposing at Debug, so a log at Info showed the stop and never the disposal. Since stopping and disposing became separate steps in 0.6.0-alpha, the order of the two in the log is what shows whether a caller stopped the endpoint before disposing it: stopped first, the log reads stopping, then disposing; disposed without stopping, disposing comes first.

## 0.6.0-alpha

- **`IEndpoint.StopAsync`: stopping an endpoint is a step of its own, separate from disposing it.** `StopAsync` runs the mirror of `StartAsync` — retract → stop sending → stop listening — then drains the inbox and the tevent observation queues and releases an exactly-once endpoint's process lock, so the endpoint's next process can claim it; the endpoint's container keeps serving until the endpoint is disposed. Disposal stops an endpoint that has not stopped yet, so existing callers change nothing. It exists for a caller whose components are bound to one thread, such as a UI thread owning windows: stopping awaits work that resumes on thread-pool threads, so an endpoint disposed without stopping first disposed its container on whichever thread that work resumed on. Stopping first, then disposing from the thread that owns those components, begins the container's disposal on that thread. A stopped endpoint never starts again: `StartAsync` on it fails loud.

## 0.5.0-alpha

- **An endpoint is declared as a class: the endpoint-declaration model.** `ExactlyOnceEndpointDeclaration<TIdentity>` / `BestEffortEndpointDeclaration<TIdentity>` (`Compze.Tessaging.Endpoints`) replace the composition callbacks. Identity is compiler-enforced through `IEndpointIdentity`'s static abstract `Name`/`Id` — usually the declaration is its own identity; a standalone identity type serves identities shared across processes. Scalar aspects are value overrides (`RequiredPeers`, `PeersNotQueuedFor`, `HandlerAvailabilityPatience`), and each tessage-handler kind has its own registration override — a virtual method receiving the minimal registrar for exactly that kind (`RegisterExactlyOnceTommandHandlers`, `RegisterExactlyOnceTeventHandlers`, `RegisterBestEffortTeventHandlers`, `RegisterTypermediaTommandHandlers`, `RegisterTueryHandlers`, `ObserveTevents`) — so the wiring rule is structural: the best-effort tier simply has no exactly-once registration overrides. What varies per deployment — transport, serializer, discovery, the actual domain database — is an `IEndpointEnvironment`, handed in when the declaration is built (`Build`); the tier's general `Declare` override receives the full `EndpointBuilder` (no longer generic — the curiously-recurring chaining type died with the callbacks) for what the registration overrides do not cover, store integrations foremost. The callback statics `ExactlyOnceEndpoint.Build` / `BestEffortEndpoint.Build` are deleted. Production and tests host the same declaration class, so they host the same endpoint by construction.
- **The inbox's acknowledged-means-will-be-handled contract now holds across crashes: the handling claim and the recovery scan.** The inbox acknowledges a tessage to its sender at admission, so a hard crash between admission and handler-commit used to lose the handler execution permanently — the row sat UnHandled forever, and no redelivery was coming because the sender had been told it arrived. Two pieces close the hole. Every handling execution now takes a **row-level handling claim** on its tessage's inbox row inside the handling transaction (`FOR UPDATE SKIP LOCKED` / `UPDLOCK+ROWLOCK+READPAST`; on sqlite the per-database write lock), held to commit, so a second execution of the same tessage — whatever produced it — skips before running any handler. And the endpoint's **inbox recovery scan** re-enqueues every admitted but unhandled tessage at start, in admission order (per pair, stream order), in the listening phase before the transport serves anything new — the receiving mirror of the outbox's recovery backlog. Specified in `Given_a_domain_database_remembering_an_admitted_but_unhandled_inbox_tessage`.
- **Exactly-once in-order delivery is enforced by construction, at both ends of every pair's delivery stream.** It used to rest on an invariant — one send stream per sender-receiver pair, head-of-line — that nothing at the receiver verified: any path that broke the invariant (most concretely, the split-brain the heartbeat lease permitted) delivered out of order silently. Now the outbox save assigns every dispatching row a **delivery stream sequence number** from a per-receiver counter row (`«Name»_OutboxDeliveryStreamCounters`) inside the save transaction — the counter row's lock serializes the pair's commits, so sequence order *is* commit order — and the connection's exactly-once send queue is keyed by it, always leading with the lowest-sequenced undelivered tessage whatever order commit hooks and the recovery backlog load enqueued in (the one legitimate double-enqueue, a commit hook racing the backlog load, collapses into a single queue entry). On the wire, every exactly-once tessage carries its `DeliveryStreamPosition`: sender, sequence number, and the attempt's **declared predecessor** — the pair's previous still-deliverable-or-received stream member, freshly computed from the durable dispatching rows, so a hole punched by sender-side stranding (an undelivered tessage whose receiver's shrunk advertisement renounced its type) is crossed exactly when the rows say it is real. The receiving inbox (`«Name»_InboxDeliveryStreamAdmissions`) admits a tessage only when the pair's admission high-water mark equals that declared predecessor, atomically with registering it; at or below the mark is acknowledged as a redelivered duplicate, and anything else is refused back into the sender's retry (`TessageRefusedAwaitingItsPredecessorException` travels the transport as the delivery's failure), which heals the stream by leading with the missing predecessor. No sender-side path — a restart race, a split brain, a future refactoring mistake — can make a receiver register a pair's tessages out of order anymore. The MsSql inbox's `MERGE`-based dedup (which could throw a unique-key violation instead of answering `Duplicate` under a concurrent redelivery) dissolved into the same admission flow.
- **The process lease becomes the process lock: one process per endpoint enforced by held exclusivity, never by a heartbeat timeout.** A heartbeat lease can never distinguish a paused-but-alive holder from a dead one — under enough load (or a debugger, or a machine sleep) a live holder's lease went stale and a claimant legitimately took the endpoint over, splitting one endpoint across two processes; CI's loaded 2-CPU runners surfaced exactly that. The enforcement is now a **process lock**: a session-scoped database lock held on a dedicated connection (`sp_getapplock` session-owned / `pg_try_advisory_lock` / `GET_LOCK`; on sqlite, which has no server sessions, an OS-level machine-wide mutex keyed on the database's identity) — it lives exactly as long as its holder, so no pause can lose it, and a crashed process's lock is released by the infrastructure, letting a restart claim the endpoint immediately: crash recovery went from waiting out a lease duration to no wait at all. A claimant finding the lock held has proof of a live holder and is refused immediately (`EndpointAlreadyRunningInAnotherProcessException`, naming the holder) — the claim-patience wait is gone, and with it `ExactlyOnceEndpointBuilder.ProcessLeaseDuration`: there is no duration anymore, nothing to tune, and the refusal is deterministic under any load. The held session is kept alive by a periodic ping, which doubles as loss detection: the ping failing means the domain database is unreachable from the holder — the one way a live holder can lose the lock — reported loud through the background-exception machinery. The catalog row keeps only advisory bookkeeping (`LockHolderDescription`, for the refusal message and administration); the lock itself is the enforcement, so a crashed process's lingering record blocks nothing.
- **Handler registration splits per communication style: `RegisterTessageBusHandlers` and `RegisterTypermediaHandlers`** (replacing the one `RegisterTessageHandlers`). Each registrar lives in its sibling's namespace and accepts exactly the kinds that sibling serves: the `TessageBusHandlerRegistrar` (`Compze.Tessaging.TessageBus`) takes tevents and exactly-once tommands — the one tommand kind `IUnitOfWorkTommandSender` accepts, enforced statically (`ForTommand` is constrained to `IExactlyOnceTommand` and async-only, so a synchronous exactly-once tommand handler is no longer even expressible) — while the `TypermediaHandlerRegistrar` (`Compze.Tessaging.Typermedia`) takes the navigated kinds: tueries, result-bearing tommands, and the void tommands a caller executes or posts expecting no answer (strictly-local and at-most-once typermedia); handing it an exactly-once tommand explodes at declaration, pointing at the bus verb. `ObserveTevents` keeps its own verb, and the `TeventObservationRegistrar` moves to `Compze.Tessaging.TessageBus` — tevents are the bus's kind. The store integrations declare through the typermedia surface alone now, which is what they always were: every store tessage is navigated. `Compze.Tessaging.Endpoints` holds what an endpoint *is* as well as how it is composed.** `IEndpoint`, `IEndpointHost`, `EndpointId`, `EndpointConfiguration`, `ReadinessTypes` and `EndpointNotReadyWithinPatienceException` moved out of `Compze.Abstractions.Hosting.Public` and now sit beside `Endpoint`, `BestEffortEndpoint` and `ExactlyOnceEndpoint`. An endpoint is the immediate-consistency boundary of the consistency law — a tessaging concept through and through — so a general-purpose abstractions package was never its truthful home. Endpoint discovery gets its own namespace, `Compze.Tessaging.Endpoints.Discovery`: `EndpointAddress`, `IEndpointRegistry`, `IEndpointAddressAnnouncer` and `IEndpointRegistryAndAnnouncer` — the concern of how endpoints find each other, separated from what an endpoint is.
- **The two conversation-protocol serializer ports move in too**, as `Compze.Tessaging.Serialization.Internal`: `ITessagingSerializer` (every tessage the pipeline sends, receives and stores) and `ITypermediaSerializer` (the typermedia conversation and its results). The document-db and plain JSON serializer interfaces stay in `Compze.Abstractions`, which is what they always belonged to.
- **The tessage type system is a package of its own: `Compze.Tessaging.Abstractions`** (namespaces `Compze.Tessaging.Public` and `Compze.Tessaging.Validation`), so that declaring tessages does not drag in the engine that delivers them. See that package's changelog.
- **Endpoints are first-class: `Endpoint.StartAsync` drives the endpoint's own lifecycle.** `StartAsync` runs the up-phases in order — listen → announce → send — and disposal already drove the mirror, so an endpoint is composed, started, and disposed with no host anywhere; an `EndpointHost` is an optional convenience starting and disposing several together, with no ordering between them (see the Compze.Hosting changelog). The six phase methods stay public on `Endpoint` for callers that script a phase deliberately — a specification stopping the listening to observe delivery waiting out downtime, a late-started endpoint. An endpoint announces its address in its own announcing phase — after its listening phase, before its sending phase — so an announced address is always one that is actually listening, in every process topology.
- **Storage belongs to the domain — an endpoint joins a domain database.** The foundation declaration names the domain database this endpoint joins (`ExactlyOnceEndpointBuilder.DomainDatabase`, filled by a database package's named extension — `SqliteDomainDatabase(...)` and kin): the database is the domain's, never the endpoint's — the domain data the endpoint's executions touch lives there, and exactly-once atomicity *is* the co-location. Each endpoint owns a **prefixed table-set** in it (`EndpointTableSet`: its inbox, its outbox and outbox dispatching, and its durable peer memory, each table prefixed `«EndpointName»_` — `Backend_InboxTessages`), which is what lets any number of endpoints store side by side in one domain database and converse exactly-once through prefixed outboxes and inboxes. The prefix makes an exactly-once endpoint's name identifier material — a letter followed by letters, digits, or underscores, at most 28 characters (PostgreSQL's 63-byte identifier limit minus the longest generated identifier) — asserted loud at composition, never sanitized silently. The domain-level tables (the type-id interner, the tevent store, the document db, the endpoint catalog) are deliberately unprefixed: they are the domain's data, shared by every endpoint that joins — on sqlite this also means co-located endpoints share one interner database, since its name derives from the domain database's.
- **The endpoint catalog and the process lock: one process per endpoint, enforced.** Every domain database carries one shared `EndpointCatalog` table — each endpoint's name, `EndpointId`, creation time, and the recorded lock holder. It enforces name uniqueness (a name only ever belongs to one endpoint, and an id never silently re-keys itself under a new name — renaming means decommissioning the old storage; both fail loud at startup) and the one-process-per-endpoint rule: the process lock (`EndpointProcessLock`, described in its own entry above) is claimed as the first act of starting to listen — whether this process may run the endpoint is decided before anything else touches the database, and a refused claim throws with the endpoint still fully un-started. The lock is released at disposal, after the observation drain, once nothing in the process writes to the domain database; every catalog act suppresses the ambient transaction — the lock is its own act.
- **Waiting sends: a send with no live route waits, bounded, instead of exploding.** Every remote-facing request/response send — a typermedia tuery or tommand navigated remotely, an exactly-once tommand whose receiver binding has no bindable receiver — now waits, within the endpoint's **handler-availability patience** (a flat 30 seconds unless the composition declares otherwise: `EndpointBuilder.HandlerAvailabilityPatience`), for the world to become right — a first contact, a known peer's return, an ambiguity resolving — then proceeds normally. Only exhausted patience fails loud, and the no-handler exception family (`NoHandlerForTypermediaTypeException`, `MultipleHandlersForTypermediaTypeException`, `NoHandlerForTessageTypeException`, `MultipleHandlersForTessageTypeException` — all public now, since they reach the sending application code) is exclusively the patience-exhausted failure: the message says what was waited for, for how long, and what the peer memory remembers — known-but-down names the remembered peer, never-seen names the probable deployment or configuration error. The exactly-once wait strictly precedes the one bind-at-send, so the exactly-once in-order guarantee is untouched; with several remembered handlers and none live, the send binds to the one that connects — live is current by definition. The external client's typermedia router keeps its immediate throws: its connections change only by its own explicit connects, so there is no discovery to wait for.
- **Readiness: `IEndpoint.AwaitReadinessAsync(ReadinessTypes, patience?)`.** Completes when the endpoint can reach a handler for every named type — its own roster serves it, an exactly-once tommand type has a bindable receiver, or a request/response type has exactly one live route: precisely the availability a send would not have to wait for, so readiness and waiting sends compose instead of overlapping. The framework-native replacement for hand-rolled startup readiness probes: awaited before opening traffic it front-loads the discovery wait, an orchestrator's readiness probe wires to it, and exhausted patience throws `EndpointNotReadyWithinPatienceException` naming every type still unavailable and what the peer memory remembers about each.
- **Peer memory answers the single-handler question for every remotable single-handler kind.** `IPeerRegistry.HandlerIdsFor` is Type-keyed now — the exact match over every advertised tuery, typermedia tommand, and exactly-once tommand — serving both the send-time receiver binding and the known-but-down vs never-seen distinction.
- **Synchrony follows the type, end to end.** The tevent publishers become sync/async pairs (`Publish`/`PublishAsync`, on the unit-of-work and independent publishers alike): `PublishAsync` serves every tevent kind, awaiting participation and the durable outbox write an `IExactlyOnceTevent`'s contract demands, while the synchronous `Publish` serves the kinds whose contract keeps sync first-class — strictly-local and best-effort — and refuses an exactly-once tevent loudly, pointing at `PublishAsync` (C# cannot exclude a subtype statically, so the type contract is enforced at the call, exactly as the handler declaration verbs enforce theirs). The tommand senders go async-only — `Task SendAsync(IExactlyOnceTommand)`, the inline in-roster execution awaited — because `IExactlyOnceTommand` is statically exactly-once. The whole pipeline beneath is genuinely async: the `ITessagingSqlLayer` members and all four backend implementations, the outbox and inbox storages, the peer vertical (`IPeerRegistry.RecordAdvertisementAsync` in the router's connect flow, the lifecycle observers), the inbox's handler execution (transaction envelope, storage marks, retry loop), the best-effort direct dispatch, and the typermedia handler executor serving the wire — with the ambient transaction flowing across every await (`ExecuteUnitOfWorkAsync`), and commit hooks bound to the transaction captured before the first await. The strictly-local navigators deliberately keep sync first-class, and the remote navigator was async-first already. The one deliberate sync-context bridge is the tevent store's, where the Teventive taggregate model raises tevents synchronously; the exactly-once delivery stream remains a deliberately synchronous dedicated-thread head-of-line pump. Session affinity became transactional in the same stroke — the thread-affinity usage guard died with the thread-pinned era (see the Compze.Internals.SystemCE changelog).
- **Observation redesigned: committed facts only, off-thread, per-observer FIFO.** An observer observes facts, and an uncommitted tevent is not yet a fact: a locally published tevent is queued for its observers when its publishing unit of work commits (`IUnitOfWorkResolver.OnCommittedSuccessfully`) — a rolled-back publish is never observed, inverting the previous fires-immediately-even-for-doomed-transactions semantics — while an arriving tevent queues on arrival, already a committed fact on its publisher. Dispatch runs off-thread on the engine's `TeventObservationDispatcher` (the name returns from the pre-engine per-path choreography, now naming the engine's one background machinery): an observer's failure never fails the caller (it routes to the background-exception reporter), an observer's latency never blocks it, and each observer's own FIFO queue keeps an observing read model seeing tevents in publish/arrival order — a tevent a participation handler publishes in response to another is observed after its cause. The dispatch pump starts with `ExecutionContext` flow suppressed, so the committing caller's ambient transaction cannot leak into observer scopes. Nothing escapes the tests or teardown: the dispatcher reports queued/dispatched transitions to the tessages-in-flight tracker, so the testing host's at-rest wait covers the observation queues (with pending observations listed in the timeout diagnostics), and an endpoint drains the dispatcher at disposal — after listening stops, while the container still serves the observers their scopes. The `ITessagesInFlightTracker` seam moves to `Compze.Tessaging.Implementation.Abstractions` (implementations to `Compze.Tessaging.Implementation`): covering observation, it stopped being a transport-only device.
- **The concrete endpoint types** (`Compze.Tessaging.Endpoints`): an endpoint is an engine given identity and a wire, and there are exactly two endpoint types, differing only in what crossing the endpoint boundary guarantees — `BestEffortEndpoint` (no database; process-lifetime peer memory, per-peer best-effort tevent queues) and `ExactlyOnceEndpoint` (everything above, plus the durable vertical: inbox, outbox, durable peer memory, and the tommand senders). Both serve all four tessage kinds, unconditionally, and each is a plain composition root driving its own lifecycle phases in readable methods. Composition choices are parameters, not plugins: `Compose(container, name, id, endpoint => ...)` hands the callback the tier's builder — the transport protocol, the endpoint's one serializer, the domain database the endpoint joins (exactly-once tier, whose named declaration registers the whole engine pairing), the topology declarations (`ParticipateIn`/`DiscoverEndpointsThrough`/`AnnounceAddressTo`, `RequirePeers`, `DoNotQueueTeventsFor`), and the same engine declaration block every composition speaks — and a missing declaration fails loud at composition, naming it. The whole endpoint feature machinery this replaces is deleted: the five endpoint features and their `Add*` extensions, `IEndpointBuilder` with `GetOrAddFeature`/`OnContainerBuilt`/`AddComponent`, the `IEndpointComponent` seam, the typed foundation (`ComposeEndpoint`/`EndpointFoundation`), the twin serializer slots, the per-style advertisement contributors (the advertisement has exactly one source now: the roster's one union projection), and the `TessagingAddress`/`TypermediaAddress` extension properties — the endpoint's one `Address` says it.
- **The pure client** (`TypermediaClient`): the third composed shape — a navigator and a transport client with no server, composed in its own container (`TypermediaClient.Compose`: the transport-client protocol, the one serializer parameter, the client's own type mappings), connecting to explicitly known addresses. It serves nothing, is discovered by nobody, and participates in no registry.
- **The consistency law's inline tommand execution**: the tommand sender (`IUnitOfWorkTommandSender`, and `IIndependentTommandSender` through it) consults the endpoint's `TessageHandlerRoster` — a tommand whose handler is in the roster executes inline, through the engine's one executor, in the sender's execution: exactly-once by construction (one transaction, no delivery machinery involved), immediate, and atomic with the sender — in-boundary failure fails the sender's execution, so everything rolls back together. Only a tommand whose handler lives elsewhere crosses the endpoint boundary, through the outbox. Because the roster is fixed per endpoint instance, a given tommand type is always-inline or never-inline for that endpoint — there is no per-send lottery. Nothing self-addressed ever crosses the wire anymore: the router's self-connection is deleted — reconciliation now excludes the endpoint's own announced address, routes lead only to *other* endpoints, and an answer claiming the endpoint's own identity fails loud (two processes under one `EndpointId` is a misconfiguration). The process-manager pattern — handling one tessage sends a follow-up tommand belonging to the same endpoint — is now in-boundary composition within the handling execution; its spec (`Given_an_exactly_once_tessaging_endpoint_declaring_no_discovery_registry`) is deliberately re-pinned from "delivered through its own inbox" to "executes inline in the sender's unit of work".
- **The LocalTessagingEngine** — the tessage-conversing heart of one container, declared in one composition block (`Compze.Tessaging.Engine`). The `TessageHandlerRoster` is the one immutable map for all four tessage kinds (replacing `TessageHandlerRegistry` and `TypermediaHandlerRegistry`), built from the declaration and closed: a second handler for a single-handler kind explodes at declaration, registration after the engine is built explodes, and every missing-handler lookup speaks one `NoHandlerException`. The `TessageHandlerExecutor` is the one implementation of handler execution, replacing the per-path choreography copies (`InProcessTeventPublisher`, `TeventObservationDispatcher`, the inbox's handler-execution switch, the direct dispatcher's and the typermedia executor's own envelopes) — a tevent's response is every compatible handler in the one unit of work, a tommand's its single handler in a unit of work, a tuery's its single handler in a scope.
- **One registration idiom everywhere**: `LocalTessagingEngine(engine => ...)` composes the engine into a plain container (replacing `InProcessTessaging()`/`InProcessTypermedia()`), and every endpoint feature and the endpoint builder speak the same verbs — `RegisterTessageHandlers(Action<TessageHandlerRegistrar>)` covering all four kinds (replacing `RegisterTessagingHandlers`/`RegisterTypermediaHandlers`/`RegisterHandlers`/`ForTommandWithResult` and the `ITessageHandlerRegistrar`/`ITypermediaHandlerRegistrar` interfaces) and `ObserveTevents(Action<TeventObservationRegistrar>)` for observation, under its own verb so the distinct semantics are visible at the declaration site (replacing `RegisterTransactionIgnoringTeventHandlers`). A registrar exists only inside its declaration callback; holding one and using it later explodes. Store integrations declare through the same surface: `RegisterTeventStore().HandleTaggregate` and `RegisterDocumentDb().HandleDocumentType` are handler contributors like any other.
- **Synchrony follows the type, enforced at declaration**: exactly-once kinds are async end to end — their handler verbs are async-only, and declaring a synchronous handler for an exactly-once tommand or an exactly-once-demanding tevent subscription explodes at declaration — while strictly-local and at-most-once kinds keep sync as first-class, with async available.
- The `Compze.Tessaging.Abstractions` package folds into `Compze.Tessaging`: the registrar interfaces (`ITessageHandlerRegistrar`, `ITransactionIgnoringTeventHandlerRegistrar` and their `CE` convenience extensions) now live in the `Compze.Tessaging.TessageHandling.Registration.Public` namespace. The separate package existed so a store could reference the registration surface without the Tessaging machinery, but no compiled code ever did — and the target design's direction is stores contributing to the engine, which the fold states in the project graph. The absorbed package's own history, preserved:
  - *0.3.0-alpha*: `ITessageHandlerRegistrar`'s `ForTevent` and `ForTommand` hand the handler an `IUnitOfWorkResolver`: every path that executes a tommand handler or delivers a participation tevent handler runs it inside a unit of work, and the signature now says so. Observation registration (`ITransactionIgnoringTeventHandlerRegistrar.ForTevent`) keeps `IScopeResolver` — observation is delivered detached from any transaction, deliberately.
  - *0.3.0-alpha*: `ITransactionIgnoringTeventHandlerRegistrar` — registers transaction-ignoring tevent handlers: observation, the one subscription-side opt-down from a tevent type's declared delivery guarantee. A separate registrar from `ITessageHandlerRegistrar`, deliberately: opting out of every delivery guarantee is visible and off the common surface.
  - *0.3.0-alpha*: `TessageHandlerRegistrarWithDependencyInjectionSupport` removed: the resolved-dependency `ForTevent`/`ForTommand` convenience overloads extend `ITessageHandlerRegistrar` itself (`TessageHandlerRegistrarCE`).
- **Waiting sends stop polling: availability is a condition wait.** A send waiting for the world to become right used to re-check the router's routes and the peer memory every 50 milliseconds. Now the router guards its state with an awaitable monitor and exposes the wait (`ITessagingRouter.TryAwaitConnectionsOrPeerMemorySatisfyingAsync`): the availability condition is evaluated under the router's state lock and re-evaluated on every state update — a connection appearing or dropping, routes rebuilding, and every peer-advertisement recording, which the connect flow always follows with a router state update — so the send proceeds the instant the world becomes right, with zero recurring wakeups. An exhausted patience is still classified from the same snapshot whose evaluation exhausted it (the condition captures what it saw), and a shutdown mid-wait still propagates immediately (the condition's lookups assert the router is not stopped). The condition is first evaluated inline on the calling thread — in the common case it already holds, and a send must not cost a thread to discover that. Only a wait that must actually block parks a thread, and it parks a dedicated thread, never a pool thread: it can span the whole handler-availability patience, and parked pool threads starve the pool — the collapse mode the named-pipe transport work exposed. Bridged through `Compze.Threading`'s new internal `TryAwaitOnDedicatedThreadAsync`.
- **An advertisement recording completes whatever domain transactions are open — the SQLite first-contact stall dies.** A handling transaction's waiting send sits inside its open unit of work awaiting exactly the peer knowledge a recording provides, and on SQLite an open transaction that wrote the domain database holds the database's whole write gate — so recording into the domain database queued every first contact racing handling behind the very transaction awaiting it, until the sender's full handler-availability patience burned. Two changes end it. The recording (`IPeerRegistry.RecordAdvertisementAsync`) is restructured consequences-first: the lifecycle observers reconcile before the advertisement is saved — their reads unenlisted, their stranding in a domain transaction of their own — the save is a transaction of its own, and the in-memory mirror learns the peer last, so nothing binds to an advertisement that is not yet durable; a crash between the steps is healed by the rerun on the peer's next advertisement, the same rerun that already covers a publish racing the recording. And on SQLite the peer registry stores in an auxiliary database of its own (`«domain-database-name».PeerRegistry` — see the `Compze.Tessaging.Sqlite` changelog), so the save commits behind its own write gate. Pinned by `Given_an_open_transaction_that_wrote_the_domain_database`, which awaits a recording inside an open transaction that wrote the domain database.
- What the outbox owes a peer follows the peer's own advertisement — the shrink half of increment 6 of the durable peer topology (`src/Compze.Tessaging/dev_docs/DONE/durable-peer-topology.md`). A shrunk advertisement is the peer's explicit renunciation, and the outbox reconciles the peer's undelivered tessages against every replaced advertisement (`Outbox.PeerLifecycleObserver`, notified by the peer registry on every recording, always before the peer's connection loads its recovery backlog): undelivered tessages of types the fresh advertisement no longer serves are **stranded, loudly** — kept, marked `IsStranded` on the dispatching row (all four SQL backends), excluded from the recovery backlog, and never destroyed, awaiting explicit resolution (`src/Compze.Tessaging/dev_docs/WIP/peer-administration.md`). The warning names the kind: renounced tevents lost their audience by that audience's own choice; no-longer-handled tommands mean someone commanded an action that now has no handler there — almost certainly a deployment error. On first contact the outbox asserts that nothing is already bound to the peer's identity: binding requires the peer to be remembered, and remembering happens at recording — nothing can be owed a peer before it is first known — so such rows are proof of a broken invariant, a loud failure, never a silent cleanup. Specified in `Advertisement_shrink_tests`.
- `DoNotQueueTeventsFor(params EndpointId[])` in the endpoint's composition — the per-peer opt-down from queue-while-down, completing increment 5 of the durable peer topology (`src/Compze.Tessaging/dev_docs/DONE/durable-peer-topology.md`): ephemerality is a property of the relationship, so an endpoint that queues for the peers it depends on can still declare, peer by peer, that it keeps nothing for one it does not care about. A tevent for a not-queued-for peer is delivered only while the peer is connected — published while it is down, it is dropped — and a delivery failure drops the peer's queued stream whole, with the subscriber resuming from tevents published after its return. Mutually exclusive with `RequirePeers`, asserted loud. Specified in `Given_a_met_distributed_tessaging_subscriber_the_publisher_does_not_queue_tevents_for`.
- `RequirePeers(params EndpointId[])` in the endpoint's composition — queue-before-first-contact, continuing increment 5 of the durable peer topology (`src/Compze.Tessaging/dev_docs/DONE/durable-peer-topology.md`): a composition declares the peers it requires by identity, and every tevent published before a required peer's first advertisement is held for it — in order, within the queue bound — with the subset matching its just-learned subscriptions delivered when it is first met. The declaration is the durable peer memory a database-less endpoint cannot keep anywhere else (it survives restarts by being code), and it makes startup deterministic: nothing a required peer should see is lost to the discovery race. The multi-process specification's 30-second publish-retry loop dissolves into one publish — each process requires the other's endpoint (`MultiProcessConversationEndpoints`), so the tevent published before discovery and its reply are both held and delivered on first contact. Specified in `Given_a_distributed_tessaging_endpoint_requiring_a_peer_it_has_never_met`.
- Best-effort tevents queue while a known peer is down — increment 5 of the durable peer topology (`src/Compze.Tessaging/dev_docs/DONE/durable-peer-topology.md`): every remembered subscriber has an in-memory queue on the publisher (`BestEffortTeventQueues`) that outlives connections, fan-out targets the peer registry's remembered subscribers instead of whoever happens to be connected, and the peer's next connection drains its queue in publish order on its return — so a routine restart of a subscriber no longer silently loses every best-effort tevent published in its absence. The drop-stream-whole failure policy is replaced by pause-stream-whole: a delivery failure drops only the one tevent in flight at the failure moment (loudly — without receiver dedup a re-send could duplicate it, and nothing on this tier is ever re-sent) while the remainder stays queued in order, resuming when the peer answers a tessage-free probe (the endpoint-information query) or reconnects. The tier's loss surface shrinks to exactly: that single in-flight tevent, a publisher crash (memory is memory), and queue overflow. The queue bound is 10,000 tevents per peer, and a publish that would exceed it fails loud, naming the peer and the bound (`BestEffortTeventQueueOverflowException`) — backpressure loses nothing while silent shedding does; the bound is enforced by slots reserved at publish inside the caller's transaction, converted on commit and released by a transaction that completes without committing. Specified in `Given_a_met_distributed_tessaging_subscriber_that_goes_down`.
- Every transport-speaking endpoint keeps peer memory — the peer registry moves from the exactly-once vertical into the distributed Tessaging core, with durability following the foundation (increment 5 of the durable peer topology, `src/Compze.Tessaging/dev_docs/DONE/durable-peer-topology.md`): an endpoint whose foundation declares Tessaging persistence remembers its peers in its database (`DurablePeerRegistry` — the previous `PeerRegistry`, renamed for what now distinguishes it), and a database-less endpoint remembers the peers it meets in memory for the life of the process (`ProcessLifetimePeerRegistry`). The registry surface speaks its own type (`RememberedPeer` — identity plus last-known advertisement) instead of the SQL layer's row type, and registration is one plain `IPeerRegistry` per endpoint instead of a component-set that was empty without exactly-once Tessaging.
- "Transient" dies as a name everywhere — increment 4 of the durable peer topology (`src/Compze.Tessaging/dev_docs/DONE/durable-peer-topology.md`). It named a delivery mechanism and leaked into the relationship model, where it is wrong: endpoints conversing without exactly-once guarantees are not transient in their relationship to each other — they depend on each other and typically know each other intimately. The middle composition tier returns to its true name, **distributed**: `AddTransientTessaging` → `AddDistributedTessaging` (`DistributedTessagingComposition`, `DistributedTessagingEndpointFeature`, `DistributedTessagingEndpointComponent`) — in-process ⊂ distributed ⊂ exactly-once, with the distributed tier being where distribution lives (transport, discovery, router) and exactly-once composing it as the guarantee vertical. The delivery rung and leg formerly named "transient" are **best-effort** — the best delivery achievable without transactions, storage, and dedup: `IBestEffortTeventDeliveryLeg`/`BestEffortTeventDeliveryLeg` (namespace `Implementation.BestEffortDelivery`), `BestEffortTeventDirectDispatcher`, `BestEffortTessagingRequestHandlers`, the connection's `BestEffortDeliveryStream`, and — in Compze.Internals.Transport/.AspNet — `TransportRequestKind.BestEffortTevent` and the HTTP route `internal/tessaging/best-effort-tevent`.
- A tommand binds to its one specific receiver at send time, chosen from what the endpoint knows rather than from what happens to be connected — increment 3 of the durable peer topology (`src/Compze.Tessaging/dev_docs/DONE/durable-peer-topology.md`): the live handler when one is connected, otherwise the sole remembered peer whose advertisement handles the type. The payoff (`Tommand_receiver_binding_tests`): a tommand sent while its known handler endpoint is down is delivered when the handler returns — previously the send itself exploded inside the caller's unit of work. Binding keeps every tessage between a sender and a receiver in that pair's single ordered, receiver-deduped delivery stream, so the exactly-once in-order guarantee holds by construction; an in-flight tommand consequently never delivers to a blue/green successor — it waits for its own endpoint — while new sends bind to the live successor. (Routing at delivery time — persist unbound, bind per attempt — was built and retracted the same day: receiver dedup is per endpoint and the received-mark is written after the transport post, so a delivered-but-not-yet-marked tommand could be re-delivered to a successor whose inbox never saw it — handled twice.) No remembered handler fails the send loud (`NoHandlerForTessageTypeException`, whose message now explains what was consulted and that first contact is the boundary); several remembered handlers with none live — a replacement whose retired peer was never decommissioned — fails loud too, naming the peers (`MultipleHandlersForTessageTypeException`). Delivery-starting connections are now looked up at commit rather than at publish/send for tevents and tommands alike, closing a window where a connection appearing in between would have delayed delivery until the next reconnect.
- Exactly-once tevent fan-out reads the peer registry — increment 2 of the durable peer topology (`src/Compze.Tessaging/dev_docs/DONE/durable-peer-topology.md`), closing the rolling-restart data-loss hole: a tevent's receivers are the remembered peers whose last-known advertisement subscribes to it (`IPeerRegistry.SubscriberIdsFor`, matching by the same wrapper-type assignability the router's routes use), never the connections that happen to be live at publish time. A subscribing peer that is down when the tevent is published gets its receiver row persisted anyway, and the recovery backlog its next connection loads delivers the tevent on its return — previously such a tevent was silently lost forever (`Tevent_delivery_to_peers_that_are_down_tests`). Delivery still starts immediately toward the live subscriber connections; enqueue ⊆ persist by construction, since the router records every advertisement before building routes from it.
- The peer registry — increment 1 of the durable peer topology (`src/Compze.Tessaging/dev_docs/DONE/durable-peer-topology.md`): an exactly-once endpoint durably remembers its peers — each peer's identity (`EndpointId`) and last-known advertisement — in its own database (`Peers` + `PeerHandledTessageTypes`, all four SQL backends). The router records every fetched advertisement (first contact creates the peer; a re-fetch replaces its stored advertisement wholesale; the endpoint itself is never a peer), the registry mirrors its storage in memory and loads it in the endpoint's listening phase.
- Tommand and tevent participation handlers receive `IUnitOfWorkResolver` — the context they require, stated in their signature: every path that executes a tommand handler runs it inside a unit of work, and so does every path that delivers a participation tevent handler — the publisher's own unit of work for a local publish (now asserted: `IUnitOfWorkTeventPublisher` throws with no ambient transaction, and `IIndependentTeventPublisher` is the interface for such callers), the inbox processing's own for an exactly-once arrival, the direct dispatch's own for a best-effort arrival. Observation handlers keep `IScopeResolver`: their delivery is detached from any transaction by contract. With the publisher asserting its transaction, the best-effort delivery leg always sends on commit — its immediate no-transaction send is deleted as unreachable. `EndpointRequestExecutor` is deleted — its two extension methods were the unnamed independent flavor, hand-rolled; `IIndependentTommandSender`/`IIndependentTeventPublisher` (registered by exactly-once and in-process Tessaging respectively) are the named concept.
- Declaring no discovery registry means the endpoint discovers nothing — it serves whatever reaches it, and its own roster serves its sends inline, but it connects to no other endpoint. The configuration fallback (`AppConfigEndpointRegistry`) is deleted: it was a never-implemented placeholder whose `NotSupportedException` crashed any no-registry endpoint at start.
- Tessaging's discovery query lives in Tessaging under its truthful name: `TessagingEndpointInformationQuery`/`TessagingEndpointInformation` (formerly `EndpointInformationQuery`/`EndpointInformation` in Compze.Internals.Transport) — it asks "which remotable tessage types do you handle", is answered only by the Tessaging feature, and consumed only by the Tessaging router, so a style-neutral name in the shared transport assembly was a lying home. Mirrors Typermedia's `TypermediaEndpointInformationQuery` exactly: each style defines its discovery payload in its own assembly, over the shared transport's style-neutral discovery mechanism. The distributed feature maps the type; the shared transport assembly no longer declares any type mappings.
- The full pipeline is named for what distinguishes it: the composition originally named `AddDistributedTessaging` became `AddExactlyOnceTessaging` (`ExactlyOnceTessagingEndpointFeature`, `ExactlyOnceTessagingComposition`, and the testing host's `ExactlyOnceTessagingTestingEndpointHostFeature` renamed along with it). With the middle composition tier being genuinely distributed in the plain-English sense, "distributed" no longer distinguished the full pipeline — its distinguishing content is the exactly-once vertical, and the delivery model's own vocabulary (participation / exactly-once / best-effort / observation) is now the composition surface's vocabulary too. ("Distributed" was later reclaimed as the middle tier's own name — see the vocabulary entry above.)
- Guarantee-free Tessaging is a composition of its own: `AddDistributedTessaging(tessaging => tessaging.NewtonsoftSerializer())` (`DistributedTessagingEndpointFeature`) is the transport-speaking Tessaging core — everything in-process Tessaging has, plus the endpoint's one transport server, the router that connects to the other endpoints, and the best-effort tevent delivery leg. It persists nothing, so it composes on the database-less `EndpointFoundation` — no outbox, no inbox, no SQL anywhere: a published `IRemotableTevent` crosses the wire best-effort, and participation and the best-effort tier are all the delivery there is (see `dev_docs/tevent-delivery-model.md`). Tessaging now splits three ways, each layer containing the one below: in-process ⊂ distributed ⊂ exactly-once — `AddExactlyOnceTessaging` composes the distributed core and adds the exactly-once vertical (inbox, outbox, and the tommand senders). Discovery (`DiscoverEndpointsThrough`/`AnnounceAddressTo`/`ParticipateIn`) and the endpoint's `TessagingAddress` belong to the distributed core; the exactly-once feature delegates. Proven across real OS processes with no database in either process (`Given_a_separate_process_hosting_a_distributed_tessaging_endpoint_discovered_through_a_shared_interprocess_registry`).
- A connection carries one ordered send stream per delivery tier the endpoint wires — `TessagingConnection` split into its `BestEffortDeliveryStream` (in-memory, drop-stream-whole; intrinsic to every connection) and `ExactlyOnceDeliveryStream` (durable, head-of-line, storage-backed recovery; carried exactly when the outbox's wiring grants the router its stream factory). The router's delivery lifecycle moved from `Outbox.StartAsync` to the distributed core's endpoint component, where it belongs — the outbox's lifecycle is its storage, now initialized in the listening phase so every connection's exactly-once stream finds it ready when host-wide sending starts.
- Every advertised non-infrastructure type must get a route, asserted loudly on both ends: `HandledRemoteTessageTypeIds` asserts the advertised set's soundness at the advertising endpoint's setup — which also moves the advertisement's TypeId-mapping validation from first-peer-query time to setup — and the router asserts route-by-route while registering. The tommand side is settled by the same assert: Tessaging routes tommands exactly-once only (the best-effort tier is a tevent concept), so a remotable non-exactly-once tommand handler fails loud instead of advertising a silently dead type. Tevent advertisement now filters on the exact shape routing serves (the translated wrapper-of-remotable type), so a wrapper-typed subscription whose inner tevent type is not remotable is truthfully absent from the advertisement instead of advertised dead.
- Tessaging's request handling split per tier: the distributed core contributes the best-effort-tevent handler (`BestEffortTessagingRequestHandlers`), exactly-once Tessaging contributes the exactly-once handlers that receive into the inbox (`ExactlyOnceTessagingRequestHandlers`) — each capability serves exactly the request kinds its wiring can honor.
- Observation — the transaction-ignoring subscription escape hatch — is built (see `dev_docs/tevent-delivery-model.md`): `RegisterTransactionIgnoringTeventHandlers` (on the endpoint builder and the in-process Tessaging feature) registers handlers that fire once, immediately, when a matching tevent is first registered — at publish time for a local publish, at inbox registration (after dedup, before transactional processing) for an exactly-once arrival, on arrival for a best-effort tevent — always in a fresh scope with any ambient transaction suppressed, undeterred by the fate of the transaction the tevent was published or is processed in. A throwing observer is reported through the background-exception reporter, never retried, and never stops the remaining observers or the triggering publish/arrival. An observation subscription joins the endpoint's remote advertisement like any other subscription, so an observer-only endpoint still pulls the tevent across the wire. There is deliberately no publish-side counterpart: code that must emit regardless of its transaction's fate suppresses the ambient transaction and publishes through `IIndependentTeventPublisher`, stating the escape explicitly at the call site (see "No publish-side escape hatch" in `dev_docs/tevent-delivery-model.md`).
- The best-effort delivery tier is built end to end (see `dev_docs/tevent-delivery-model.md`): a published `IRemotableTevent` whose type declares no exactly-once guarantee now crosses the wire best-effort. `IUnitOfWorkTeventPublisher` routes it through the endpoint's best-effort delivery leg — on commit, so a rolled-back transaction never leaks a tevent — each subscriber connection carries an in-memory best-effort stream delivering in order while deliveries succeed, and the receiving endpoint dispatches the arriving tevent directly to its handlers in their own scope and transaction, with no inbox, no dedup and no retry. A delivery failure drops the connection's remaining queued best-effort stream *whole* — the unit of loss is the stream, never a single tessage mid-stream — and tessages published afterwards form a new live stream; a failed handling on the receiving side is reported through the background-exception reporter and the tevent is gone. The transport acknowledgement is written after the handlers have executed, so single-in-flight-per-destination keeps handling in send order.
- The endpoint-wide tevent publication mode is gone; `IUnitOfWorkTeventPublisher` (in Compze.Abstractions) is the one way to publish a tevent, routing each by the delivery contract its type declares. `InProcessTessagingEndpointFeature` — the style's synchronous core, into which `TessageHandlingEndpointFeature`/`AddTessageHandling` dissolve — registers the publisher; `ExactlyOnceTessagingEndpointFeature` composes it, and wiring the outbox is what wires the exactly-once tevent delivery leg the publisher routes every `IExactlyOnceTevent` through. `InProcessOnlyTeventStoreTeventPublisher`, `DistributedTeventStoreTeventPublisher`, and the in-process/distributed mutual exclusion are removed — declaring both features now composes, exactly as Typermedia's split always has. `IInProcessTeventPublisher` is internal: the in-process delivery behind the publisher, not a public seam.
- `IUnitOfWorkTeventPublisher.Publish` wraps a tevent published without a publisher-identifying wrapper before routing, and the inbox wraps tevents received from the wire the same way.
- The visibility sweep reaches this package: non-public machinery moves below `_internal`/`_private` namespace sections — the markers that replaced the old `Internal`/`Private` spelling — and types and members are narrowed to the least visibility that compiles.

## 0.4.0-alpha

- The router's reconciliation is signal-driven: between passes it waits on the registry's change signal (`IEndpointRegistry.AwaitPossibleMembershipChange`), so an endpoint announcing or retracting propagates at signal latency instead of at the old once-per-second poll. The periodic pass remains (once a second) for what no signal can carry: a crashed process's addresses disappearing, and retrying connections that failed.
- Declaring no discovery registry means the endpoint discovers nothing — it serves whatever reaches it, converses in-process, and self-sends, but connects to no other endpoint. The configuration fallback (`AppConfigEndpointRegistry`) is deleted: it was a never-implemented placeholder whose `NotSupportedException` crashed any no-registry endpoint at start.
- The router's connection to the endpoint's own inbox is a documented, specified capability rather than a leftover: an exactly-once tommand routes to whichever endpoint advertises its type, the sender itself included, so a tommand an endpoint sends that its own handlers serve rides the outbox → own-inbox pipeline with the same delivery semantics as any other tommand (asynchronous, its own transaction, exactly-once) — the process-manager pattern. The endpoint's own address needs no discovery, so this works with no registry declared (`Given_an_exactly_once_tessaging_endpoint_declaring_no_discovery_registry`). The comments justifying the self-connection by the removed tommand scheduler are rewritten to this surviving rationale.
- Tessaging's discovery query lives in Tessaging under its truthful name: `TessagingEndpointInformationQuery`/`TessagingEndpointInformation` (formerly `EndpointInformationQuery`/`EndpointInformation` in Compze.Internals.Transport) — it asks "which remotable tessage types do you handle", is answered only by the Tessaging feature, and consumed only by the Tessaging router, so a style-neutral name in the shared transport assembly was a lying home. Mirrors Typermedia's `TypermediaEndpointInformationQuery` exactly: each style defines its discovery payload in its own assembly, over the shared transport's style-neutral discovery mechanism. The transient feature maps the type; the shared transport assembly no longer declares any type mappings.
- `NetworkTopologyQuery`/`NetworkTopology` are deleted: an endpoint could answer "whose addresses do you know" from its registry, but nothing anywhere sent the query. If seed-endpoint topology bootstrap is ever wanted (reach one member, learn the membership), it should be designed as part of the cross-machine discovery story, not kept as an unadvertised orphan. Its handler registration was also the only reason the serving side touched the endpoint registry.
- The full pipeline is named for what distinguishes it: `AddDistributedTessaging` is `AddExactlyOnceTessaging` (`ExactlyOnceTessagingEndpointFeature`, `ExactlyOnceTessagingComposition`, and the testing host's `ExactlyOnceTessagingTestingEndpointHostFeature` renamed along with it). With transient Tessaging being genuinely distributed in the plain-English sense, "distributed" no longer distinguished the feature — its distinguishing content is the exactly-once vertical, and the delivery model's own vocabulary (participation / exactly-once / transient / observation) is now the composition surface's vocabulary too.
- Guarantee-free Tessaging is a composition of its own: `AddTransientTessaging(tessaging => tessaging.NewtonsoftSerializer())` (`TransientTessagingEndpointFeature`) is the transport-speaking Tessaging core — everything in-process Tessaging has, plus the endpoint's one transport server, the router that connects to the other endpoints, and the transient tevent delivery leg. It persists nothing, so it composes on the database-less `EndpointFoundation` — no outbox, no inbox, no SQL anywhere: a published `IRemotableTevent` crosses the wire best-effort, and participation and the transient tier are all the delivery there is (see `dev_docs/tevent-delivery-model.md`). Tessaging now splits three ways, each layer containing the one below: in-process ⊂ transient ⊂ exactly-once — `AddExactlyOnceTessaging` composes the transient core and adds the exactly-once vertical (inbox, outbox, tommand scheduler, service bus session). Discovery (`DiscoverEndpointsThrough`/`AnnounceAddressTo`/`ParticipateIn`) and the endpoint's `TessagingAddress` belong to the transient core; the exactly-once feature delegates. Proven across real OS processes with no database in either process (`Given_a_separate_process_hosting_a_transient_tessaging_endpoint_discovered_through_a_shared_interprocess_registry`).
- A connection carries one ordered send stream per delivery tier the endpoint wires — `TessagingConnection` split into its `TransientDeliveryStream` (in-memory, drop-stream-whole; intrinsic to every connection) and `ExactlyOnceDeliveryStream` (durable, head-of-line, storage-backed recovery; carried exactly when the outbox's wiring grants the router its stream factory). The router's delivery lifecycle moved from `Outbox.StartAsync` to the transient core's endpoint component, where it belongs — the outbox's lifecycle is its storage, now initialized in the listening phase so every connection's exactly-once stream finds it ready when host-wide sending starts.
- The setup-time wiring rule is real: on an endpoint whose composition wires no exactly-once machinery, registering a handler for a tessage type that declares the exactly-once contract fails at setup naming the types — observation subscriptions included, since an observation subscription joins the advertisement and observing a remote exactly-once tevent still requires receiving it exactly-once. An arriving exactly-once tessage on such an endpoint is refused loud (its transport server serves no handler for the request kind), so the tessage stays undelivered on the sender — never silently downgraded.
- Every advertised non-infrastructure type must get a route, asserted loudly on both ends: `HandledRemoteTessageTypeIds` asserts the advertised set's soundness at the advertising endpoint's setup — which also moves the advertisement's TypeId-mapping validation from first-peer-query time to setup — and the router asserts route-by-route while registering. The tommand side is settled by the same assert: Tessaging routes tommands exactly-once only (the transient tier is a tevent concept), so a remotable non-exactly-once tommand handler fails loud instead of advertising a silently dead type. Tevent advertisement now filters on the exact shape routing serves (the translated wrapper-of-remotable type), so a wrapper-typed subscription whose inner tevent type is not remotable is truthfully absent from the advertisement instead of advertised dead.
- Tessaging's request handling split per tier: the transient core contributes the transient-tevent handler (`TransientTessagingRequestHandlers`), exactly-once Tessaging contributes the exactly-once handlers that receive into the inbox (`ExactlyOnceTessagingRequestHandlers`) — each capability serves exactly the request kinds its wiring can honor.
- Observation — the transaction-ignoring escape hatches — is built (see `dev_docs/tevent-delivery-model.md`). Subscribe side: `RegisterTransactionIgnoringTeventHandlers` (on the endpoint builder and the in-process Tessaging feature) registers handlers that fire once, immediately, when a matching tevent is first registered — at publish time for a local publish, at inbox registration (after dedup, before transactional processing) for an exactly-once arrival, on arrival for a transient tevent — always in a fresh scope with any ambient transaction suppressed, undeterred by the fate of the transaction the tevent was published or is processed in. A throwing observer is reported through the background-exception reporter, never retried, and never stops the remaining observers or the triggering publish/arrival. An observation subscription joins the endpoint's remote advertisement like any other subscription, so an observer-only endpoint still pulls the tevent across the wire. Publish side: `ITransactionIgnoringTeventPublisher` (in Compze.Abstractions) is the ordinary `ITeventPublisher` with the ambient transaction suppressed — participation dispatches detached from the caller's transaction, observation fires, and the transient leg sends right away instead of on commit; it loudly rejects any tevent implementing `IMustBeSentTransactionally`.
- The background-exception reporter is registered by the in-process Tessaging core (observation needs it in every composition) instead of by exactly-once Tessaging, which composes the core.
- The transient delivery tier is built end to end (see `dev_docs/tevent-delivery-model.md`): a published `IRemotableTevent` whose type declares no exactly-once guarantee now crosses the wire best-effort. `ITeventPublisher` routes it through the endpoint's transient delivery leg — on commit when a transaction is present (a rolled-back transaction never leaks a tevent), immediately otherwise — each subscriber connection carries an in-memory transient stream delivering in order while deliveries succeed, and the receiving endpoint dispatches the arriving tevent directly to its handlers in their own scope and transaction, with no inbox, no dedup and no retry. A delivery failure drops the connection's remaining queued transient stream *whole* — the unit of loss is the stream, never a single tessage mid-stream — and tessages published afterwards form a new live stream; a failed handling on the receiving side is reported through the background-exception reporter and the tevent is gone. The transport acknowledgement is written after the handlers have executed, so single-in-flight-per-destination keeps handling in send order.
- The router's exactly-once-only tevent routing gate is gone: a route is registered for every advertised remotable tevent subscription, matching stays pure wrapper-type assignability, and which delivery leg a matched tevent travels is decided by the published tevent's own type — not by routing.
- The loud unwired-leg publish failure is real: an endpoint that wires any remote tevent delivery but not the leg a published tevent's contract demands fails the publish with an error naming the missing leg. Zero wired legs remains the deliberately in-process composition, where participation already serves every subscriber that can exist.
- The endpoint-wide tevent publication mode is gone; `ITeventPublisher` (in Compze.Abstractions) is the one way to publish a tevent, routing each by the delivery contract its type declares. `InProcessTessagingEndpointFeature` — the style's synchronous core, into which `TessageHandlingEndpointFeature`/`AddTessageHandling` dissolve — registers the publisher; `ExactlyOnceTessagingEndpointFeature` composes it, and wiring the outbox is what wires the exactly-once tevent delivery leg the publisher routes every `IExactlyOnceTevent` through. `InProcessOnlyTeventStoreTeventPublisher`, `DistributedTeventStoreTeventPublisher`, and the in-process/distributed mutual exclusion are removed — declaring both features now composes, exactly as Typermedia's split always has. `IInProcessTeventPublisher` is internal: the in-process delivery behind the publisher, not a public seam.
- Exactly-once Tessaging fails loud at setup when the endpoint's foundation is missing: adding the feature asserts that the transport protocol, Tessaging persistence, and Tessaging serializer are declared, each failure naming the missing declaration — instead of a dependency-resolution error deep inside the container. `ExactlyOnceTessagingComposition` is the feature's compose surface (its serializer slot).
- Tessaging no longer runs a transport server of its own: it contributes its request handling to the endpoint's one transport server (`EndpointTransportServerFeature`, which `ExactlyOnceTessagingEndpointFeature` composes). `IInbox` slims to receiving (`StartAsync`/`ReceiveAsync`) — the inbox no longer owns a server or an address, which also dissolves the inbox/server constructor cycle. `AnnounceAddressTo` now delegates to the shared feature: the announced address is the endpoint's one transport-server address, announced once the whole host is listening.
- Fixed: in-order delivery was lost across a sender restart. Recovery reloaded the undelivered backlog ordered by retry metadata (`RetryCount`, `LastAttemptTime`) — inbox-style thinking misapplied to the outbox — so a tessage stuck retrying at the head of the queue came back last, inverting send order. `GetUndeliveredTessagesForEndpoint` now orders by the outbox tessage table's monotonic `GeneratedId` in every SQL backend, re-establishing head-of-line on the oldest undelivered tessage.
- Named-pipe Tessaging: the named-pipe endpoint transport (`NamedPipeEndpointTransport()`, in `Compze.Internals.Transport`) carries Tessaging cross-process with no ASP.NET Core anywhere in the process. The endpoint's transport server also answers endpoint-discovery queries, so discovery bootstraps through the same address exactly as with HTTP.
- Tessaging's transport is protocol-free: one `TessagingRequestHandlers` contribution receives arriving tessages and one `TransportMessagePoster` posts them, both over the endpoint transport — the named-pipe and HTTP variants of both are gone, and with them the `Compze.Tessaging.Hosting.AspNetCore` assembly. `ExactlyOnceTessagingEndpointFeature` registers both itself; the composing layer declares only the endpoint's transport protocol (`NamedPipeEndpointTransport()` / `AspNetCoreEndpointTransport()`).
- `IInbox` is registered `WithServiceResolver()`: the named-pipe inbox transport server delivers received tessages to the inbox while the inbox owns and starts the server — the constructor cycle is broken by depending on a deferred `IServiceResolver<IInbox>`.
- The in-process bus routes exclusively by wrapper type: `ForTevent<TTevent>` keys an inner tevent type subscription under `IPublisherIdentifyingTevent<TTevent>` and unwraps at delivery, while a subscription to a wrapper type receives the wrapper itself - publisher-conscious subscription (subscribe to `IManagerTevent<IEmployeeTevent>` and receive only the employee tevents a manager published). Subscribing to a tevent type and subscribing to its wrapper receive exactly the same tevents.
- `ITeventPublisher.Publish` wraps a tevent published without a publisher-identifying wrapper before routing, and the inbox wraps tevents received from the wire the same way.
- `ForTevent` now validates the subscribed type with the subscription rules (interfaces only) instead of the general message-type rules, matching the in-memory dispatcher.
- Fixed: registering a second tevent handler whose subscription resolves to an already-registered routing key threw instead of appending the handler.
- The wire carries the fully wrapped tevent: the outbox stores and transmits the wrapper under the closed wrapper type's `TypeId`, endpoints advertise tevent subscriptions in their translated wrapper form, and the router matches wrapped tevents against those advertised wrapper types. Publisher identity crosses endpoints with zero information loss - a remote endpoint can subscribe publisher-consciously (to `IMyTaggregateTevent<IMyTaggregateTevent>`) and receive the wrapped tevent exactly as the taggregate published it. Exactly-once deduplication is unchanged: the dedup identity is the wrapped tevent's own `Id`, carried as transport-envelope data.
- `IOutbox.PublishTransactionally` and `ITessagingRouter.SubscriberConnectionsFor` take the wrapped tevent (`IPublisherIdentifyingTevent<IExactlyOnceTevent>` - covariance makes the wrapped tevent statically exactly-once), so handing them an unwrapped tevent - which no wrapper-typed route would ever match - is a compile error instead of a silent routing no-op.
- The publisher-identifying wrapper carries only publisher identity, not delivery-guarantee markers. `IPublisherIdentifyingTevent<out TTevent>` is the sole wrapper interface; the guarantee lives on the wrapped tevent and is read via covariance. The dedup identity for the exactly-once path is the wrapped tevent's own `Id`, extracted once at the outbox entry and carried as transport-envelope data (so the same delivery/storage path serves both tevent-wrappers and tommands). The earlier `IRemotablePublisherIdentifyingTevent<>`/`IExactlyOncePublisherIdentifyingTevent<>` tiers, which mirrored the inner's guarantee interfaces onto the wrapper, are removed.
- Fixed: an endpoint whose multiple subscriptions matched the same tevent was returned once per matching route by `SubscriberConnectionsFor`, so the outbox saved duplicate dispatching rows for it and delivery failed with a primary-key violation. An endpoint is one subscriber however many of its advertised subscriptions match.

## 0.3.1-alpha

- Fixed packaging: the `_docs` markdown files were packed into the NuGet package as contentFiles, so installing the package injected linked `_docs\*.md` items into consuming projects. They no longer ship in the package.

## 0.3.0-alpha

- Internal refactoring; updated for the restructured Compze package layout.

## 0.2.0-alpha.1

Refactoring.

## 0.1.0-alpha.3

- Initial pre-release
