# Endpoint, peer, administration and hosting terminology

[renaming-drive-endpoints-peers-hosting](pow:49e73499644cfb934c45192a1928ceeb) follows the [term sheet](../term-sheet.md).

## Peer discovery, handler availability and tessages in flight

| Before | After | Meaning |
|---|---|---|
| `_private.RememberedPeers` | `_private.KnownPeerMap` | In-memory index of known peers by endpoint id. |
| `HandlerAvailability.BindOfAReceiver` | `HandlerAvailability.ReceiverBinding` | Binds a tommand to one receiver at send time. |
| `HandlerAvailability.WaitForTheOneLiveRoute` | `HandlerAvailability.SingleLiveRouteWait` | Waits for exactly one live typermedia route. |
| `TessagesInFlightTracker.NonThreadSafeImplementation` | `TessagesInFlightTracker.TrackerState` | Delivery, handling and observation state under the tracker lock. |

- A **known peer** is discovered on its first advertisement and stays known while offline.
  The peer registry indexes subscriptions and handlers. The **handler map** describes local handlers.
- The **handler-availability timeout** limits the wait for a single handler.
  A tommand can bind to a sole known offline receiver.
- A failed **handling attempt** leaves the tessage in flight until handling ends.
  On disposal the testing host reports **unobserved handling failures**.

## Administration

| Before | After | Meaning |
|---|---|---|
| `_private.ThisEndpointAdministrationNavigator` | `_private.LocalAdministrationNavigator` | Executes administration tueries and tommands in process. |
| `DroppingDispatchQueue.NonThreadsafeState` | `DroppingDispatchQueue.QueueState` | Queue and pending drop notifications under one lock. |
| `Tevents.TypedByTheTessage` | `Tevents.TypedAdministrationTeventFactory` | Creates the typed tevent for the runtime tessage type. |
| `Given_an_exactly_once_tommand_the_receiver_marked_failed.when_it_is_retried_and_retried_again_while_its_retry_is_being_tried` | `Given_an_exactly_once_tommand_the_receiver_marked_failed.when_it_is_retried_and_retried_again_while_its_retry_is_being_handled` | Concurrent retries. |

- A failed **handling attempt** increments the failed handling attempt count. The **failing duration** measures elapsed time.
- A full publishing or observer queue reports **dropped tevents**. The earliest drop determines where to resume reading.

## Discovery and process locks

| Before | After | Meaning |
|---|---|---|
| `_internal.IEndpointAddressAnnouncerTellingOfASuccessor` | `_internal.IHandoverAwareEndpointAddressAnnouncer` | Announces an expected successor during address retraction. |
| `EndpointCatalog.EndpointHandedOverDuringItsStartException` | `EndpointCatalog.EndpointHandoverDuringStartupException` | A request interrupted startup after the endpoint was claimed. |
| `EndpointProcessLock.ALookForAnAsk` | `EndpointProcessLock.HandoverRequestPollResult` | Distinguishes poll failure, no request and an active requester. |

- A **handover timeout** limits the requester's wait for the lock holder. A **successor announcement timeout**
  limits the registry lookup's wait for the successor. Each **poll** reads the current handover request.

## Endpoint lifecycle and composition

| Before | After | Meaning |
|---|---|---|
| `Endpoint.Wire` | `Endpoint.EngineLifecycleAdapter` | The endpoint's part in the engine's lifecycle. |
| `_private.EndpointStoppedOnAFatalFailureDuringItsStartException` | `_private.FatalEndpointStartupException` | A fatal stop interrupted startup. |

- A **claim callback** runs before handling starts. A **handover request callback** runs after startup
  when another process requests the endpoint. Monitoring ends when the endpoint stops.
- The builder validates the **handler map**, registers **tier components** and initializes **endpoint tables**.
  The testing host supplies a default **test tommand runner lock folder**.
- A retry policy compares the **failing duration** with its **maximum retry duration** and may give up on **permanent failure**.

## Routing

| Before | After | Meaning |
|---|---|---|
| `Routing.EndpointSupersededByANewerInstanceException` | `Routing.EndpointInstanceSupersededException` | The older best-effort instance stops. |
| `Routing.RegisteredEndpointOfAnotherProtocolVersion` | `Routing.ProtocolIncompatibleEndpoint` | A registered endpoint with a different transport protocol version. |
| `ExactlyOnceDeliveryStream.DeliveryAttempt` | `ExactlyOnceDeliveryStream.DeliveryAttemptResult` | Delivered, retry immediately or retry with backoff. |

- A **routing condition** is evaluated against live connections and known peers.
- A **delivery attempt** sends a batch of consecutive sequence numbers. Each tessage declares its predecessor.
  **Outbox cleanup** follows acknowledgement. A rejected batch may need an immediate retry after recording
  a previously admitted stranded tessage.
- An **unqueued peer** has offline queueing disabled. A failed delivery drops the backlog for that peer.

## Endpoint registries and hosts

| Before | After | Meaning |
|---|---|---|
| `NamedRegistry.AnnouncementOfAParticipant` | `NamedRegistry.ParticipantAnnouncement` | One participant's current announcement. |
| `RegistryConnection.FieldsToSend` | `RegistryConnection.OutboundBuffer` | Collects protocol fields in their existing order. |
| `RegistryState.HandOver` | `RegistryState.Handover` | The endpoint id and its successor announcement deadline. |
| `_private.ActOnEachEndpoint` | `_private.EndpointOperationBatch` | Runs startup or shutdown across endpoints. |
| `_private.FailedActOfAnEndpoint` | `_private.EndpointOperationFailure` | A failure attributed to one endpoint and operation. |
| `_private.EnvironmentInTheTestingHostsEndpointRegistry` | `_private.TestingEnvironmentWithEndpointRegistry` | Registers the host's discovery registry. |
| `_private.EnvironmentWithoutTheTestingHostsEndpointRegistry` | `_private.TestingEnvironmentWithoutEndpointRegistry` | Provides transport, tracking and optional persistence. |
| `_private.EnvironmentWithTheTommandRunnerLocksOfTests` | `_private.TestTommandRunnerLockEnvironment` | Supplies the shared test lock folder. |

- A **participant** sends **announcement updates** and receives **membership updates** over a duplex connection.
  Each update contains the full set for the next observed version.
- A **fatal stop** stops the remaining endpoints. The testing host reports unobserved fatal stops on disposal.
- The registry file format, network field order, process directory environment variable, cleanup key and lock paths are unchanged.

## Specification infrastructure

A **completion timeout** bounds a call under a blocked thread pool. On timeout, the diagnostics record the blocked thread stack.
A **test process directory** has an inherited path and a shared cleanup flag. A **temporary endpoint registry** owns its files.
The **published tevent recorder** observes the taggregate's tevent stream in publication order.

| Before | After |
|---|---|
| `FileSystem.ProcessesHoldingAFile` | `FileSystem.FileHolderDiagnostics` |
| `Infrastructure.FinalizersRunAtTheEndOfTheTestRun` | `Infrastructure.AssemblyFinalizerFixture` |
| `Hosting.EndpointRegistryInATemporaryDirectory` | `Hosting.TemporaryEndpointRegistry` |
| `Net.TcpListenerOnAFreePort` | `Net.EphemeralPortTcpListener` |
| `Teventive.TeventsPublishedBy` | `Teventive.PublishedTeventRecorder` |
| `EveryThreadPoolThreadHeld.CallOnAThreadOfItsOwn` | `BlockedThreadPool.DedicatedThreadCall` |
| `Threading.EveryThreadPoolThreadHeld` | `Threading.BlockedThreadPool` |
| `XUnit.ExplicitTestInAChildProcess` | `XUnit.ExplicitTestProcess` |

## Database and transport fixtures

The **matrix** selects a transport, a database pool, persistence and a container. A **nonresponding peer** accepts a request without replying.
An **independent session** has no connection pooling or automatic enlistment. The **process lock sessions** use the existing application string.
The fixtures capture command connections, inject failures and observe retries without changing any SQL text.

| Before | After |
|---|---|
| `Sql.ConnectionOfADatabaseCommand` | `Sql.DatabaseCommandConnectionCapture` |
| `Sql.ReservedDatabasesOfEachSqlLayer` | `Sql.ReservedDatabaseExtensions` |
| `Matrix.CurrentTestsConnectionFailingEndpoint` | `Matrix.MatrixConnectionFailingEndpoint` |
| `Matrix.CurrentTestsEndpointHost` | `Matrix.MatrixEndpointHost` |
| `Matrix.CurrentTestsTypermediaClient` | `Matrix.MatrixTypermediaClient` |
| `Matrix.EnvironmentJoiningANamedDomainDatabase` | `Matrix.NamedDomainDatabaseEnvironment` |
| `Matrix.PeerWithholdingItsAnswer` | `Matrix.NonRespondingPeer` |
| `SimulatedEndpointOfALaterProtocolVersion.OnANamedPipe` | `SimulatedNextVersionEndpoint.NamedPipeEndpoint` |
| `SimulatedEndpointOfALaterProtocolVersion.ListeningOnASocket` | `SimulatedNextVersionEndpoint.SocketEndpoint` |
| `SimulatedEndpointOfALaterProtocolVersion.OnTcp` | `SimulatedNextVersionEndpoint.TcpEndpoint` |
| `Matrix.SimulatedEndpointOfALaterProtocolVersion` | `Matrix.SimulatedNextVersionEndpoint` |
| `Matrix.TheTransportProtocol` | `Matrix.TestTransportProtocol` |
