# Navigating a typermedia API

Code navigates remotable typermedia APIs through `IRemotableTypermediaNavigator`, other endpoints' and its own endpoint's
alike. It gets remotable tueries' results and posts at-most-once typermedia tommands, each to the one endpoint that serves
its type, found the way endpoints find each other: no addresses, no routes, nothing to configure. When several endpoints
serve the same API, each tuery and tommand carries the endpoint it goes to, and the code that navigates it stays the same:
see [An API that several endpoints serve](endpoint-addressed-tessages.md).

## The navigating endpoint

The navigator belongs to an endpoint, or, in a process that hosts none, to a
[`TypermediaClient`](~/docs/tessaging/on-one-machine.md#calling-endpoints-from-a-process-that-hosts-none). The two behave
the same, except that a client serves no types itself. This endpoint serves nothing either: it navigates the accounts API of
[Declaring a typermedia API](declaring-an-api.md), and requires the type mappings of its tueries and tommands:

[!code-csharp[](navigating.cs#navigating_endpoint)]

Both endpoints are hosted here in one process, in the environment of the [Endpoints](~/docs/tessaging/endpoints.md#the-environment)
page. In separate processes, the code is the same: see [Processes on one machine](~/docs/tessaging/on-one-machine.md).

[!code-csharp[](navigating.cs#hosting)]

The navigator is a singleton, so an application's own classes take it as an ordinary constructor dependency.

## One step at a time

`GetAsync` gets a tuery's result, `PostAsync` posts a tommand and returns its result, and each has a synchronous form,
`Get` and `Post`:

[!code-csharp[](navigating.cs#one_step_at_a_time)]

Each step takes its tuery or tommand from the resource the step before returned. Getting the start takes no round trip:
it creates its result itself.

The synchronous forms are synchronous throughout, not waits on the asynchronous ones. A call waits on the calling thread
alone, and needs no free thread-pool thread, so it isn't blocked while the process's pool threads are busy.

A call to a tuery or tommand the navigating endpoint serves itself runs its handler on the calling thread, and so runs
only a synchronous handler. On encountering a handler that returns a `Task`, `Get` or `Post` fails before the handler runs,
saying to call `GetAsync` or `PostAsync`, or make the handler synchronous.

## Navigation specifications

A `NavigationSpecification` describes a whole navigation as one value, step by step, and runs nothing until it is
navigated:

[!code-csharp[](navigating.cs#navigation_specification)]

- **`NavigationSpecification.Get(tuery)` starts at a tuery, and `NavigationSpecification.Post(tommand)` at a tommand,**
  or, the same, `tuery.Get()` and `tommand.Post()`.
- **`Get` follows a link, and `Post` submits a form,** each built from the result of the step before.
- **`Select` takes what the navigation is after** from the result of the step before, with no round trip:

[!code-csharp[](navigating.cs#get_and_select)]

A specification navigates on any remotable navigator, with `navigator.NavigateAsync(specification)`,
`navigator.Navigate(specification)` or `specification.NavigateOn(navigator)`, and can be navigated as often as needed. So
an API can publish its common navigations as specifications, for its clients to navigate as they are or to extend with
more steps, from its [tapi](~/docs/concepts.md#tapi), which needs only Compze.Tessaging.Abstractions.

## What a navigation guarantees

- **One deadline covers the call.** Pass the cancellation token first, then a deadline. For example,
  `navigator.GetAsync(tuery, cancellationToken, RemoteCallDeadline.Seconds(30))` includes the wait for a route,
  transport capacity, and the reply. A duration fixes its instant when the deadline is created. Omitting the
  deadline gives the whole navigation five minutes, including every step in a composed navigation.
- **Each side uses its own clock.** The caller and receiver each use the `TimeProvider` registered in their
  container, which defaults to `TimeProvider.System`. When a specification registers a test clock for the caller,
  create the deadline with that same clock, for example `RemoteCallDeadline.Seconds(30, clock)`. The overloads
  without a clock use system time. A call carries the time left when it is sent. The receiver counts that time
  from arrival, so its clock can show a different date. The caller still enforces the original deadline.
- **The handler can cooperate.** A handler that takes a `CancellationToken`, after its scope or unit of work, is
  passed the call's token, which signals caller abandonment, expiry or forced stop. `IRemoteTypermediaCall`,
  resolved from the handler's scope or unit of work, gives the same token, and the call's `Deadline`, which can be passed
  unchanged to an onward call where remote navigation is permitted. An endpoint that stops normally waits for the
  handler, and the caller gets its result. A [forced stop](~/docs/tessaging/readiness-and-waiting-sends.md#when-the-endpoint-stops-normally),
  such as when the handler still runs after 30 seconds, can end a submitted tommand's call with
  `TessageOutcomeUnknownException`, and have a tuery asked again, while its handler is still running. The endpoint keeps
  the handler's scope alive until it finishes.
- **Caller cancellation follows .NET conventions.** `RemoteCallCanceledException` derives from
  `OperationCanceledException` and carries the original token. `MayHaveExecuted` indicates whether a repeated post
  could duplicate work. Deadline expiry gives the corresponding execution outcome with a `TimeoutException`
  cause. A handler can still finish after its caller gives up waiting.
- **It waits for a server.** A navigation to a type that no connected endpoint serves waits for one, within the
  navigating endpoint's handler-availability timeout, and a navigation to a type that two connected endpoints serve
  waits for that to resolve. An endpoint-addressed tuery or tommand waits for its own endpoint. A call that the server
  rejects because it is stopping, or that can't reach the server's process any more, wasn't executed: it waits for the
  server's next process in the same way, and is sent again. See [Readiness and waiting sends](~/docs/tessaging/readiness-and-waiting-sends.md),
  also for [what to catch when no server comes in time](~/docs/tessaging/readiness-and-waiting-sends.md#when-no-handler-comes-in-time).
- **A server that stops normally loses no call,** such as when a new version of its process replaces it. It finishes and
  answers the calls that had arrived when its stop began, and every later one waits for its next process. See
  [Calls during a restart](~/docs/tessaging/readiness-and-waiting-sends.md#calls-during-a-restart).
- **A tuery whose connection is lost is asked once more.** That isn't part of a normal stop. It happens when the server's
  process crashes or is killed, when its stop is forced, or when the network fails, while the tuery is on its way or being
  executed. The navigating endpoint asks the same process if it is still there, and otherwise waits for the server's next
  process. In a navigation of several steps, only that tuery is asked again, not the steps before it. If the connection is
  lost a second time, or no next process comes in time, the call fails with `TessageOutcomeUnknownException`. A tommand is
  not sent again, since it may have taken effect.
- **So a tuery's handler can run twice for one call, and must only read.** Its first run may still be going when the second
  begins. If a handler changes something, its tessage is a tommand.
- **Never within a transaction.** Navigating from code within a transaction fails at once: a remote tuery or tommand
  can't take part in the caller's transaction, so it never seems to.
- **Its own endpoint's API too.** A type the navigating endpoint serves itself is executed there, at once, even when
  another endpoint serves the type too, unless the tuery or tommand is addressed to that other endpoint. It is executed as another endpoint would execute it: serialized, in a scope or
  unit of work of its own, with the same guarantees, and the caller gets copies of what the handler returned. Only the
  wire is skipped. So an API that moves to another endpoint changes nothing for the code that navigates it.
- **A rejected call can be repeated safely.** A `TessageNotExecutedException` means the request was never sent or was
  rejected before execution, for example when no server came in time, or when the receiver cannot resolve the payload type or
  deserialize its body.
- **A receiver of another Compze version may be impossible to call.** Two processes whose Compze packages speak different
  versions of the transport's protocol can't converse, so neither connects to the other. A navigation that only such a receiver
  could serve waits for a server, and then fails with a `NoHandlerForTypermediaTypeException`. Its `FailedConnections` has the
  receiver's address, with a `ProtocolVersionMismatchException` that names the version each process speaks. A process that
  launches the receiver can replace it with one that runs its own Compze packages, and call again. If the receiver has
  taken the place of one that the caller had discovered, the call fails with another `TessageNotExecutedException`, whose
  message says which of the two processes to upgrade.
- **A handler's failure reaches the caller** as a `TessageHandlerFailedException`. Its `Message` is one long text for
  diagnosis, with the address, the kind of call, and the handler's exception with its stack trace. Two properties give
  the parts that an application shows or logs: `OriginalExceptionType`, the full .NET name of the type of the handler's
  exception, and `OriginalExceptionMessage`, that exception's message alone. If the handler returned a result that
  can't be serialized, they give the type and the message of the exception that the serialization failed with.
  - **The type is for showing and logging only.** Code that makes decisions by it breaks when the exception is renamed.
  - **A situation that the application foresees belongs in the result of its tuery or tommand,** not in an exception's
    message. From a result the caller knows what the situation is, and can act on it. An exception's message is only
    text, and an unforeseen error's looks the same.
- **What a failed tommand leaves done depends on its kind.** An at-most-once tommand's unit of work rolls back if the
  handler throws or if its result cannot be serialized and encoded in UTF-8. A non-transactional tommand's handler leaves
  done what it did before it threw. A result failure ends the attempt without repeating the handler.
- **A call can end without the caller knowing whether it took effect.** `TessageOutcomeUnknownException` means execution
  may have taken effect. Consult application state before repeating an uncertain post. A server that stops normally never
  causes it. What can cause it:
  - **The connection is lost before a tommand's reply arrives:** the server's process crashes or is killed, its stop is
    forced, or the network fails.
  - **The caller stops waiting once the call has been sent:** the call's deadline expires, or the `TypermediaClient` that
    sent it is disposed.
  - **The acknowledgement of the handler's commit is lost** between the server and its database.
- **An at-most-once tommand's transactional effects commit at most once for each post.** A handler that throws is not
  run again, unless the endpoint's domain database chose its unit of work as a deadlock's victim, which the database's own
  error code indicates. Then it is run again at once, in a new unit of work, up to five times in all, and its effects outside
  the transaction, such as an email sent, happen again with each run. A failure during commit ends the attempt. The
  caller cannot determine whether the commit took effect. A tuery handler that throws is not run again.
- **A non-transactional tommand's handler runs at most once for each post,** and is never run again, not even after a
  deadlock, so what it does outside the database happens at most once for each post. Nothing but the call's deadline
  limits how long it runs: at the deadline its token is cancelled, and the caller gets `TessageOutcomeUnknownException`
  at once, while the handler runs on until it returns.
- **Nothing deduplicates posts.** Posting the same tommand twice executes it twice. The navigator never sends
  a tommand again by itself once it may have been executed.
