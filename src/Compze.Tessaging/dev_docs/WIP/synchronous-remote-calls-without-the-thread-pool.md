# Synchronous remote calls that need no thread-pool thread

> **Compze dropped its HTTP transport, Compze.Tessaging.Transport.AspNetCore, on 2026-12-05** (Magnus, topic
> `4a831db160a2428ea3f79264dad43fb2`). What this document says of HTTP and ASP.NET Core is history.

Design for topic `274330df508746019883f3673acaf4b2`, 2026-12-03. Approved for building the same day, and built on branch
`tessaging-synchronous-calls`: this describes what was built, with what the building changed marked as such.

**A synchronous `Post`, `Get` or `NavigateOn` gets a path of its own, synchronous from the navigator down to the
connection, and every connection does its reading and writing on two threads of its own with blocking calls only. The
calling thread then waits for its reply and finishes the call itself, and no step needs a thread-pool thread. Asynchronous
callers keep their code path, and share the same connections. The exactly-once delivery streams' code doesn't change.
HTTP is the exception: in .NET 11 `HttpClient.Send` opens a new connection on the thread pool, which the spike below
confirmed.**

## The problem

`IRemotableTypermediaNavigator.Post` and `Get` were `PostAsync(...).WaitUnwrappingException()` and
`GetAsync(...).ResultUnwrappingException()`. The calling thread blocks, and the asynchronous work it waits for needs a
free pool thread at every step: the route wait resuming, `ClientConnection`'s writer writing the request, its reader
receiving the reply, and every continuation up to the navigator. When the process blocks its pool threads, as the
DbPool's 128 synchronous units of work on 4 processors do, the reply arrives in milliseconds and is read after about
100 seconds. The backlog's `dev_docs/TODO/synchronous-paths-that-need-a-free-thread-pool-thread.md` has the history.

## Threading, before and after

| | Before | After |
|---|---|---|
| Synchronous caller | blocks on the asynchronous call | runs the call itself: route wait, encoding, enqueueing, waiting for its reply, decoding, all on its own thread |
| Waiting for a route | `TessagingRouter`'s asynchronous condition wait | the same condition, as a blocking wait on the router's monitor (`IAwaitableMonitor.TryAwait`), for a synchronous caller |
| `ClientConnection` | `Task.Run`: asynchronous open, then an asynchronous reader loop and writer loop, each resuming on the pool | a reader thread and a writer thread of its own, with blocking calls only, from the connect to the close |
| A reply reaching its caller | the reader completes a `TaskCompletionSource`, whose continuation runs on the pool | the reader records the reply under the connection's monitor: a synchronous caller wakes from its monitor wait; an asynchronous caller's task completes, as now |
| A call's deadline, a connection timeout | `System.Threading.Timer`, `CancelAfter` and `CancelAsync`, all on the pool | `Transport.DedicatedThreadTimer`, a thread of Tessaging's own that runs callbacks when their time comes, such as cancelling a token synchronously |
| Server side, `ServerConnection` | asynchronous | unchanged |
| Delivery streams | their own named threads, sending through `IEndpointTransportClient.SendAsync` | unchanged; their requests ride the connection's new threads |

Cost: two threads for each open client connection, which is one for each peer address a process calls over named pipes
or TCP, and one `Transport.DedicatedThreadTimer` thread per process. They block in reads and waits, and use no processor while they do.
The endpoint's side costs no thread: only a synchronous caller needs a path without the pool, and a caller is always on
the client side. A hub serving hundreds of clients, such as Cloyt's UI and every CLI invocation, keeps serving them
asynchronously; each of those clients pays two threads in its own process for its connection to the hub. Keeping the
server asynchronous costs nothing extra, since the client and the server share only `ExchangeFraming`, and
`ClientConnection` and `ServerConnection` are separate classes already.

## The synchronous path, layer by layer

Each layer gets a synchronous member beside its asynchronous one. What is shared, such as building the request, reading
the result and classifying a failure, is factored out, so that the two members differ only in how they wait.

| Layer | Asynchronous, unchanged | Synchronous, new |
|---|---|---|
| `RemotableTypermediaNavigator` | `PostAsync`, `GetAsync` | `Post`, `Get`: their own `Navigate`, with `NavigateAsync`'s validation, and one classification of how a call ended that both share (`RemoteCallLifetime.IsCallCancellation`, `RemoteCallLifetime.CreateCallerException`) |
| `NavigationSpecification`, `NavigationSpecification<TResult>` | `NavigateOnAsync` steps | a synchronous `Navigate` in each step, calling the navigator's `Get` and `Post` |
| `ITypermediaRouting`: `TypermediaRouting`, `TypermediaClientRouter` | `PostAsync`, `GetAsync` | `Post`, `Get` |
| `IHandlerAvailability` | `IHandlerAvailability.AwaitTypermediaHandlerAddressAsync` | `IHandlerAvailability.AwaitTypermediaHandlerAddress`, a blocking wait with the same timeout |
| `ITessagingRouter` | `ITessagingRouter.TryAwaitRoutingConditionAsync` | `ITessagingRouter.TryAwaitRoutingCondition`, `IAwaitableMonitor.TryAwait` on the same monitor |
| `ITypermediaTransport` | `PostAsync`, `GetAsync` | `Post`, `Get` |
| `IEndpointTransportClient` | `SendAsync` | `Send`: `FramedConnectionEndpointTransportClient` and `HttpEndpointTransportClient` |
| `ClientConnection` | `ExchangeAsync` | `ExchangeSynchronously` |

A pure client's connect got the same, on 2026-12-04 (topic `2170db22a9a5477bb7c9b4ceeb41ee65`), so that synchronous code that
must connect before it navigates, such as the DbPool service's client inside a synchronous reservation, needs no pool thread
either:

| Layer | Asynchronous, unchanged | Synchronous, new |
|---|---|---|
| `TypermediaClient`, `ITypermediaClientRouter` | `ConnectAsync` | `Connect` |
| `IEndpointInformationQueryTransport` | `GetAsync` | `Get`, sending the advertisement query through `IEndpointTransportClient.Send` |

`RemoteCallLifetime` stays one class for both kinds of caller, and comes in two kinds of its own. `RemoteCallLifetime.CreateForCaller`, a call a
caller makes: `Transport.DedicatedThreadTimer` ends it at its deadline, and ending it cancels its token synchronously, on the thread that
ends it: the timer's, the caller's own cancel, or the endpoint's stop. Only Tessaging's own code registers on that token,
so nothing of a consumer's runs on those threads, and `caf()` keeps every asynchronous continuation on the pool.
`RemoteCallLifetime.CreateForExecution`, on the server side, whose token handlers see: `Transport.DedicatedThreadTimer` enforces its deadline too, and ending it
cancels its token on the pool, as before.

## One connection, both kinds of caller

Both kinds of caller share one multiplexed `ClientConnection`, with one queue, one id space and one window:

- **Enqueueing:** a caller encodes its request frame and appends its exchange to the connection's one queue of exchanges
  waiting to be written, in the order they arrive. This is all under the connection's monitor, as now.
- **Writing:** the writer thread claims the head of the queue, gives it the next exchange id, moves it to the in-flight
  exchanges, and writes the frame whole, with a blocking write. It claims an exchange only while fewer exchanges are in
  flight than the negotiated window. That replaces the window's `SemaphoreSlim`: the queue itself is the wait for a slot,
  first come first served for both kinds of caller, where `SemaphoreSlim` would let blocked callers overtake awaiting
  ones. An abandoned exchange the writer had already claimed stays in flight until its reply arrives, so it keeps its
  slot, as it does today. Cancellation frames are written ahead of requests, as now.
- **Reading:** the reader thread reads each reply frame with blocking reads and, under the monitor, hands the reply to
  the in-flight exchange with its id.
- **Waiting, the only difference:** a synchronous caller waits on the connection's monitor until its exchange has ended,
  woken by the reader's update; an asynchronous caller awaits a task the same update completes.
- **Abandoning:** the caller's cancel or the deadline ends the wait. The same `Abandon` as today then removes an
  unclaimed exchange from the queue, or, for a claimed typermedia exchange, queues a cancellation frame. A synchronous
  caller runs it on its own thread.
- **Opening:** the reader thread opens the connection, negotiates, and only then starts the writer. Exchanges enqueued
  meanwhile wait in the queue, so the separate wait for the connection to be ready goes. A connection that fails to open
  ends every waiting exchange as never sent, and `FramedConnectionEndpointTransportClient` tries a replacement
  connection, as now.
- **Closing:** a close ends every exchange as today: those waiting to be written as never sent, those in flight as
  unanswered. It disposes the stream, which ends a blocking read or write under way: a socket does so itself, and so does
  `OverlappedPipeStream`, below. The two threads then end.

## Exactly-once in order: what the change touches

Exactly-once delivery rides these connections: a delivery stream's request is one exchange like any other. Its
guarantee is carried by mechanisms this change leaves alone, and by connection properties it keeps:

| Guarantee | Carried by | After the change |
|---|---|---|
| In order | `TessagingConnection.ExactlyOnceDeliveryStream.SendLoop`: head of line, one request in flight per peer pair, the next only after the reply. The receiver checks each request's `DeliveryStreamPosition` and refuses one whose predecessor it lacks. | Code unchanged. It still calls `SendAsync` and waits for the reply before the next send. |
| No duplicates | The receiver drops a copy it already has. | Server side unchanged. |
| Acknowledgement | The success reply to the exchange, matched by exchange id: `MarkAsReceivedAsync` follows it. | Ids are claimed under the monitor by one writer and written in the order claimed, as by today's one writer loop. The reader matches replies by id, as today. |
| What a failure means | Closed before written: never sent, retried on a replacement connection. Written and unanswered: may have been delivered, so the stream records a failure and sends again, and the receiver drops the copy. | `Close` classifies exactly as today. Opening before writing keeps "not yet written" true for everything still queued. |
| Across reconnects | Connection numbers in the `ClientIntroduction`, and `ServerPeer.Reader`, so a new connection is read only after the one it replaces. | Unchanged. |
| The receiver's window | The client never has more exchanges in flight than the window, so the server's limit holds. | The writer's claim condition enforces it, counting abandoned-but-unanswered exchanges, as the semaphore did. |

The change is in how frames get onto and off the wire, not in which frames, in what order, or what a reply means. The
existing specifications for exactly-once delivery, handover and reconnects run unchanged against it.

## Each transport

**Named pipes on Windows.** The client handle stays overlapped, which lets a read and a write be pending at once: a
handle opened for synchronous I/O serializes them, and a pending read would block every write. Reads and writes go
through `RandomAccess.Read` and `RandomAccess.Write`, which on an overlapped handle issue the I/O and wait on a kernel
event, with the event's low bit set so that no completion reaches the pool (decompiled from .NET 11:
`RandomAccess.ReadSyncUsingAsyncHandle`). `PipeStream.Read` would not do: on an overlapped pipe it is
`ReadAsync(...).GetAwaiter().GetResult()`. `NamedPipeClientStream.Connect(timeout)` connects synchronously and keeps
`CurrentUserOnly`. `OverlappedPipeStream` does the reads and writes. Disposing it cancels the pipe's pending I/O with the
Windows function `CancelIoEx`, until every read and write has ended, and only then closes the pipe, so that no call uses a
closed handle. Built differently from the design, which interrupted the threads: an interrupt that arrives after a read
has returned stays pending, and ends whichever wait the thread blocks in next, the connection's own bookkeeping included.
`CancelIoEx` is one small interop declaration, for which Compze.Tessaging now allows unsafe blocks.

**Named pipes on Linux and macOS.** .NET's pipes are Unix domain sockets there. The client is created without
`PipeOptions.Asynchronous` and only ever used synchronously, so its socket stays blocking. A close disposes it, which
ends a blocking call, as for TCP.

**TCP.** A blocking `Socket.Connect`, then blocking reads and writes through `NetworkStream`, with Nagle off and
keepalive on as now. On Linux a socket once used asynchronously is non-blocking for good, and its synchronous calls then
wait for a pool thread, so nothing on the client's socket is ever asynchronous, the connect included. The connect's
patience disposes the socket when it runs out, which ends a blocking connect: the pattern .NET's own
`HttpConnectionPool` uses for a synchronous connect. The pool-free-timer keeps that patience.

**HTTP.** A synchronous caller sends through `HttpClient.Send`, on a `SocketsHttpHandler` of its own, so that no
asynchronous call ever touches its connections: a connect callback that connects with a blocking call, HTTP/1.1, and its
idle and lifetime limits off, because the pool's scavenger starts an asynchronous zero-byte read on every idle
connection, after which the next synchronous request on it waits for that read. On a connection already open,
`HttpClient.Send` needs no pool thread. **But .NET 11 opens every new HTTP/1.1 connection on the pool, for `Send` too**
(`HttpConnectionPool.InjectNewHttp11ConnectionAsync` starts with a forced yield to the pool), so a synchronous call that
needs a new connection waits for a pool thread. See "Decided: HTTP's new connections".

**Servers.** `ServerConnection`, `FramedConnectionServer`, the listeners and the ASP.NET Core server stay asynchronous, with
no threads of their own: a server's handlers run on its pool anyway, and a server may hold hundreds of connections.
`ExchangeFraming` keeps its asynchronous reads and writes for them, and gains blocking ones for the client.

## What the spike showed

A console spike on .NET 11, Windows 11, with every worker thread of the pool held, maximum lowered to the 32 threads it
had, each blocked:

| Scenario | Result |
|---|---|
| Named pipe: a reader thread and a writer thread, `RandomAccess` on the overlapped handle, 20 frames echoed | finished, 104 ms |
| Named pipe: `Thread.Interrupt` of a pending `RandomAccess.Read` | `ThreadInterruptedException` in 2 ms; the pipe then echoed another frame (not used in the end: see above) |
| TCP: blocking connect, a reader thread and a writer thread, 20 frames echoed | finished, 102 ms |
| TCP: dispose under a pending blocking `Receive` | `SocketException` at once |
| HTTP: `HttpClient.Send` on an open pooled connection | finished, 1 ms |
| HTTP: `HttpClient.Send` that has to open a connection | hung until the hold ended |

Linux isn't verified here: no Linux runtime on this machine. The specifications below run on Linux in CI, which is what
proves the socket claims there.

## What stays as it is

- **A synchronous call to a type the endpoint serves itself**, through `TypermediaLoopback`, still waits on the
  asynchronous handler pipeline in this process. Executing in-process handlers synchronously is the local navigators'
  part of the backlog. A `todo:urgent` stays at that wait.
- **A route not yet discovered:** a synchronous call waits for it without the pool, but discovery itself is the router's
  background work, on the pool.
- **The asynchronous path, the delivery streams and their own synchronous waits, the server side, and the DbPool's
  asynchronous `ConnectionStringFor`.** They have topics of their own.
- **HTTP's new connections:** see "Decided: HTTP's new connections".

## How the specifications prove it

- **`Threading.EveryThreadPoolThreadHeld`, in Compze.Tests.Infrastructure,** holds every worker thread: it lowers the pool's
  maximum to the threads it has, blocks each, runs the call under test on a thread of its own, and restores the pool.
  Nothing can then run on the pool, not even a thread the pool adds, so a call that finishes needs no pool thread at all.
  A call that doesn't finish in time fails with the pool's state, and with whether it finished once the pool was
  released, which proves it was waiting for a pool thread. Its specifications run in the xUnit collection
  `SpecificationsHoldingEveryThreadPoolThread`, never beside other tests. `ThreadPoolCE` in Compze.Internals.Testing does
  the opposite, adding idle threads, so it isn't reused.
- **The server in another process:** the endpoint host process of the multi-process specifications, which spoke named
  pipes only, has a transport argument, so it serves over the test's transport: named pipes, TCP or HTTP. Its existing
  specifications run on all three now.
- **What must finish with every pool thread held,** for each transport, `[PCT]`, in
  `Given_a_separate_process_hosting_a_typermedia_endpoint_discovered_through_a_shared_interprocess_registry.after_a_first_synchronous_tuery.while_every_thread_pool_thread_of_this_process_is_held`:
  synchronous `Get`, `Post`, `Post<TResult>` and a two-step `NavigateOn`; a call whose deadline passes while the handler
  holds it, which must fail on time with the deadline's exception; a call its caller cancels from another thread.
  The first call, made before the pool is held, waits out discovery, which runs on the pool. It also opens the
  connection, so no specification makes a call that opens one: over pipes and TCP, discovery has opened it already.
- **The CI symptom itself,** in `when_four_times_as_many_synchronous_tueries_as_the_thread_pool_has_threads_are_made_from_it_at_once`:
  four times as many synchronous calls as the pool has threads, made from pool work items at once, the pool's minimum
  lowered to the processor count, must all be answered within ten seconds.
- **Red first:** on the code before the synchronous path, every held-pool specification timed out over pipes, TCP and
  HTTP, each call finishing 0 ms after the pool was released.
- **A stall of the harness's own, found by the CI-symptom specification:** the endpoint host process writes its log to
  its console, which the specification process read with `Process.BeginOutputReadLine`, whose reads complete on the
  specification process's pool. Under the flood the pipe filled, the host's handlers blocked writing their log lines, and
  the calls waited for replies that never came. `EndpointHostProcessHandle` now reads the host's console on threads of
  its own. Taking stacks of both processes found it: 64 of the host's handler threads were in `ConsoleLogBackend.Write`.

## Decided: HTTP's new connections

With `HttpClient`, a synchronous HTTP call needs no pool thread on an open connection, but needs one whenever it opens a
connection: the first call to a peer, and each time concurrent calls need another connection. Under a flood like the
DbPool's, such a call would still stall. Of the two ways, Magnus left the choice to compze-owner-rep and this design's
author, who chose the first (2026-12-03):

1. **Chosen: accept it for HTTP.** `HttpClient.Send` on a handler of its own, as above, with the remaining wait marked at
   `HttpEndpointTransportClient.Send` by a `todo:` that says why. Named pipes and TCP are fully covered.
2. **Not chosen: a synchronous HTTP/1.1 exchange of Tessaging's own,** over a blocking socket, for synchronous callers
   only: fully pool-free, but a small HTTP client to keep correct, TLS included, where everything else uses .NET's.

## Increments

Each built with 0 warnings and passed, and each is a commit of its own:

1. `Threading.EveryThreadPoolThreadHeld`, and the endpoint host process speaking the test's transport.
2. `Transport.DedicatedThreadTimer`, with `RemoteCallLifetime` on it.
3. `ClientConnection` on its two threads with blocking I/O, one queue for both kinds of caller, the transports' blocking
   open, and `OverlappedPipeStream`: the existing suite green, asynchronous callers unchanged.
4. The synchronous path from the navigator to `ClientConnection.ExchangeSynchronously`, with its specifications, red
   before and green after on named pipes and TCP.
5. HTTP, as decided.
6. The CI-symptom specification, the harness reading the host's console on threads of its own, documents and changelog.
