# Engine, typermedia, transport and tessage abstractions

[renaming-drive-engine-typermedia-transport](pow:95bdf51310fe5cd86412912beb0eb782)
follows the [term sheet](../term-sheet.md).

## Handler registration

The **handler map** is the immutable `HandlerRegistration.TessageHandlerMap` built when registration closes.
A **registered handler** preserves its synchronous or asynchronous form. The public lookups return asynchronous
delegates. The **dynamic observer subscription types** determine which subscriptions the endpoint advertises
for dynamic observers. An observation contains matching tevents in publication order.

| Before | After | Meaning |
|---|---|---|
| `TeventObserverRegistration.EachTevent` | `TeventObserverRegistration.PerTevent` | One observation per matching tevent. |
| `TeventObserverRegistration.EachUnitOfWork` | `TeventObserverRegistration.PerUnitOfWork` | One observation per committed unit of work with matching tevents. |
| `TessageHandlerMap_specification.Answer` | `TessageHandlerMap_specification.Result` | Result of a handler lookup specification's tessage. |
| `declared_by_an_endpoint.TheApplicationsEndpointDeclaration` | `declared_by_an_endpoint.ApplicationEndpointDeclaration` | Declares the same handlers as the plain container. |
| `Given_one_method_declaring_an_applications_handlers_and_observers.TheApplicationsTuery` | `Given_one_method_declaring_an_applications_handlers_and_observers.ApplicationTuery` | Strictly local tuery used in both compositions. |

## Engine lifecycle

| Before | After | Meaning |
|---|---|---|
| `_private.IWireOfTheEngine` | `_private.IEndpointLifecycle` | The endpoint callbacks for shutdown, handover and dynamic subscriptions. |
| `_private.TheEngineOfTheContainer` | `_private.ContainerEngineAccessor` | Looks up the engine during cleanup without creating it. |
| `_private.AdmissionOfUnitsOfWork` | `_private.UnitOfWorkAdmission` | Tracks the units of work admitted to publish or send. |
| `LocalTessagingEngine.RefusalOfTheCommitOfTheUnitOfWorkTheStopRunsIn` | `LocalTessagingEngine.StopCallerCommitRejection` | Rejects the stop caller's commit during preparation. |
| `LocalTessagingEngine.StopStarter` | `LocalTessagingEngine.StopTrigger` | Explicit stop, disposal, internal fatal failure or handover. |
| `LocalTessagingEngine.Stopping` | `LocalTessagingEngine.StopOperation` | Coordinates the stop phases and handover. |

The **stop target** identifies the endpoint or engine. **Pending units of work** exclude the **stop caller's unit of work**.
A **grace period** precedes a forced stop. The **final join** bounds the caller's wait after a forced stop.
A **handover timeout** applies after the stop phases. **Unreported stop failures** are reported at disposal.

## Tevent observation

| Before | After | Meaning |
|---|---|---|
| `TeventObservationDispatcher.ObservationsOfAUnitOfWork` | `TeventObservationDispatcher.UnitOfWorkBatch` | One unit of work's publications for observers. |
| `ObserverDispatchQueue.PlaceOfAUnitOfWork` | `ObserverDispatchQueue.UnitOfWorkPosition` | The pending position committed or withdrawn with the transaction. |
| `ObserverDispatchQueue.NonThreadSafeState` | `ObserverDispatchQueue.DispatchQueueState` | Pending observations, pump status and final call callbacks. |

A **pending commit** has entered preparation. Its batch receives one **queue position** per matching observer,
including dynamic observers added during commit. The **queue drain timeout** applies independently to each queue.

## Typermedia

| Before | After | Meaning |
|---|---|---|
| `_private.TypermediaRequestRefused` | `_private.TypermediaRequestRejectedException` | Deserialization or handler lookup failed before execution. |
| `_private.TypermediaHandlerFailure` | `_private.TypermediaHandlerFailureException` | Failure in the handler or during result preparation. |

An endpoint waits for a **single handler address** within the **handler availability timeout**.
A client checks its explicit connections immediately. **Upgrade guidance** identifies the process with the older
protocol version. A **deadlock retry** starts a new unit of work. The transport reports the underlying exception.

## Transport requests and responses

| Before | After | Meaning |
|---|---|---|
| `Transport.DeliveryRefusedAwaitingItsPredecessorException` | `Transport.DeliveryRejectedAwaitingPredecessorException` | Reports the last admitted sequence number for a delivery rejected by the inbox. |
| `TransportTessage.InComing` | `TransportTessage.Incoming` | Received body, with optional deserialization cache. |
| `TransportTessage.OutGoing` | `TransportTessage.Outgoing` | Serialized body and delivery metadata. |

**Rejected before execution** is outcome 5. **Rejected awaiting predecessor** is outcome 7 with the last admitted
sequence number. Both retain their wire values. **Endpoint discovery** still serializes the same
`Advertisement.EndpointInformation` and `Advertisement.SubscriptionNotificationSupport` properties.

## Remote call lifetime

| Before | After | Meaning |
|---|---|---|
| `RemoteCallLifetime.EndedBy` | `RemoteCallLifetime.CancellationReason` | The first signal determines why the call ended. |
| `RemoteCallLifetime.HowItsTokenIsCancelled` | `RemoteCallLifetime.TokenCancellationMode` | Inline for the caller, thread pool for asynchronous execution and a dedicated thread for synchronous execution. |
| `Transport.PoolFreeTimer` | `Transport.DedicatedThreadTimer` | Process-wide timer independent of the thread pool. |
| `PoolFreeTimer.Scheduling` | `DedicatedThreadTimer.ScheduledCallback` | A callback ordered by due time and sequence number. |

The **remote call budget** comes from the caller's deadline or the remaining milliseconds in the request.

## Connection establishment

| Before | After | Meaning |
|---|---|---|
| `Transport.ConnectionListenerOutsideAnyEndpoint` | `Transport.StandaloneConnectionListener` | Accepts connections without an endpoint. |
| `Tcp.TcpConnectByName` | `Tcp.TcpHostConnector` | Resolves a host and overlaps attempts across address families. |

A **connection timeout** covers DNS and connection attempts. TCP **connection refused** retains the socket term.
**Keepalive** uses an idle time, interval and retry count. Named pipes retain the unversioned and versioned prefixes,
URI scheme, connection attempt timeout and cancellation retry interval.

## Framed connections

| Before | After | Meaning |
|---|---|---|
| `FramedConnections.ConnectionEnded` | `FramedConnections.ConnectionErrors` | Distinguishes disconnects from unexpected failures. |
| `FramedConnections.ServerEndOfAConnection` | `FramedConnections.ServerConnectionStream` | Records when the server closed its end. |
| `FramedConnections.ConnectionClosedByTheServerException` | `FramedConnections.ServerClosedConnectionException` | I/O interrupted by the server closing its connection. |
| `FramedConnections.NoServerAtTheAddressException` | `FramedConnections.NoServerAtAddressException` | No server available at the requested address. |

The **preface prefix** and **protocol version** precede the introduction. The **open and negotiate timeout**
bounds the client's wait. The **rejected client close timeout** bounds the server's wait after a version mismatch.

## Tessage validation

The **design rules** validate tessage types. A **violation message** describes the combination that failed.
The public design rules, mapping identifiers and serialized properties are unchanged.

| Before | After |
|---|---|
| `TessageTypeInspector.MustBeITessage` | `TessageTypeInspector.TessageInterfaceRequirement` |
| `TessageTypeInspector.CannotBeBothTommandAndTevent` | `TessageTypeInspector.TommandTeventExclusion` |
| `TessageTypeInspector.CannotBeBothTommandAndTuery` | `TessageTypeInspector.TommandTueryExclusion` |
| `TessageTypeInspector.CannotBeBothTeventAndTuery` | `TessageTypeInspector.TeventTueryExclusion` |
| `TessageTypeInspector.CannotBeBothRemotableAndStrictlyLocal` | `TessageTypeInspector.RemotableStrictlyLocalExclusion` |
| `TessageTypeInspector.CannotForbidAndRequireTransactionalSender` | `TessageTypeInspector.TransactionalSenderConflictRule` |
| `TessageTypeInspector.WrapperTeventInterfaceMustBeGenericAndDeclareTypeParameterAsAsOutParameter` | `TessageTypeInspector.GenericWrapperTeventCovarianceRule` |
| `TessageValidator.AttemptToSendStrictlyLocalTessageRemotelyException` | `TessageValidator.StrictlyLocalTessageRemoteSendException` |
| `Validation.ITessageThatIsBothATommandAndATevent` | `Validation.ITommandTevent` |
| `Validation.TessageThatMustBeSentTransactionallyYetIsTypermedia` | `Validation.TransactionRequiredTypermediaTessage` |

## Framed connection specifications

| Before | After |
|---|---|
| `FramedConnections.HandPlayedClientConnection` | `FramedConnections.TestClientConnection` |
| `FramedConnections.HandPlayedPeer` | `FramedConnections.TestServerPeer` |
| `HandPlayedPeer.OnANamedPipe` | `TestServerPeer.NamedPipePeer` |
| `HandPlayedPeer.OnTcp` | `TestServerPeer.TcpPeer` |

The **client handshake** consists of the preface and introduction. A **timeout token** bounds the specification's
wait. The **handler deadline offsets** use the send and response times.

## Typermedia specifications

A **loopback** request runs on the navigating endpoint. A **tuery result** can be copied across that boundary.
**External actions** occur outside the database. Their transaction records are tested separately. The mapped
tessages retain all GUIDs and serialized members. Endpoint identity strings remain unchanged.

| Before | After |
|---|---|
| `Typermedia.TueryAnswer` | `Typermedia.TueryResult` |
| `Typermedia.TueryBothEndpointsHandle` | `Typermedia.SharedTuery` |
| `Typermedia.TueryOnlyTheSecondEndpointHandles` | `Typermedia.SecondEndpointOnlyTuery` |
| `Typermedia.TueryServedByTheLateEndpoint` | `Typermedia.LateEndpointTuery` |
| `Typermedia.TueryNothingServes` | `Typermedia.UnhandledTuery` |
| `Typermedia.TueryTheNavigatingEndpointServes` | `Typermedia.LoopbackTuery` |
| `Typermedia.TommandTheNavigatingEndpointServes` | `Typermedia.LoopbackTommand` |
| `Typermedia.ThrowingTommandTheNavigatingEndpointServes` | `Typermedia.ThrowingLoopbackTommand` |
| `Typermedia.TheAnswerTuery` | `Typermedia.NumberTuery` |
| `Typermedia.RememberNumberWithoutAnsweringTommand` | `Typermedia.RecordNumberVoidTommand` |
| `Typermedia.RememberNumberTommand` | `Typermedia.RecordNumberTommand` |
| `Typermedia.OutsideActionAnswer` | `Typermedia.ExternalActionResult` |
| `Typermedia.ActOutsideTheDatabase` | `Typermedia.ExternalActionTommand` |
| `Typermedia.ActOutsideTheDatabaseWithoutAnswering` | `Typermedia.ExternalActionVoidTommand` |
| `Typermedia.FailOutsideTheDatabase` | `Typermedia.FailingExternalActionTommand` |
| `Typermedia.ActOutsideTheDatabaseUntilCancelled` | `Typermedia.CancellableExternalActionTommand` |
| `Typermedia.RecordThenActOutsideTheDatabase` | `Typermedia.RecordedExternalActionTommand` |
| `Typermedia.RecordThatAnOutsideActionBegins` | `Typermedia.RecordExternalActionStartTommand` |
| `Typermedia.TommandDeclaringBothKinds` | `Typermedia.DualKindTypermediaTommand` |
| `NavigationSpecification_specification.AnsweringEndpointDeclaration` | `NavigationSpecification_specification.ServingEndpointDeclaration` |
| `Given_an_endpoint_navigating_typermedia_it_serves_itself_through_handlers_registered_in_their_asynchronous_forms.after_each_synchronous_call_is_refused` | `Given_an_endpoint_navigating_typermedia_it_serves_itself_through_handlers_registered_in_their_asynchronous_forms.after_each_synchronous_call_is_rejected` |
| `Given_a_pure_client_connecting_to_an_address_where_nothing_listens.EndpointThatStopsDeclaration` | `Given_a_pure_client_connecting_to_an_address_where_nothing_listens.StoppedEndpointDeclaration` |
| `Typermedia.When_a_pure_client_connects_to_an_address_where_nothing_answers_the_connect` | `Typermedia.When_a_pure_client_connects_to_an_address_where_nothing_responds_to_the_connection_attempt` |
| `Given_an_endpoint_serving_non_transactional_typermedia_tommands.when_a_remote_caller_posts_one_whose_handler_answers` | `Given_an_endpoint_serving_non_transactional_typermedia_tommands.when_a_remote_caller_posts_one_whose_handler_returns_a_result` |
| `Given_an_endpoint_serving_non_transactional_typermedia_tommands.when_a_remote_caller_posts_one_whose_handler_answers_nothing` | `Given_an_endpoint_serving_non_transactional_typermedia_tommands.when_a_remote_caller_posts_one_whose_handler_returns_no_result` |
