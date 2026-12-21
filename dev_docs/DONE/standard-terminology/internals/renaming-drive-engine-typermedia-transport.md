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
tessages retain all GUIDs and serialized members. Fixture endpoint identifiers are local to the specification run.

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

## Engine specifications

The **handler dependencies** identify the registration overload under test. An **observer gate** blocks an
invocation while the specification checks cancellation, shutdown or disposal. A **blocked commit** fixes the
order in which the observer sees committed publications.

| Before | After |
|---|---|
| `with_an_observer_held_while_observing_the_first_of_its_tevents.ComponentOfTheObserversScope` | `with_an_observer_held_while_observing_the_first_of_its_tevents.ObserverScopeComponent` |
| `Given_a_container_composing_a_LocalTessagingEngine.with_an_observer_of_each_numbered_tevent_and_one_of_each_unit_of_works` | `Given_a_container_composing_a_LocalTessagingEngine.with_one_observer_per_tevent_and_one_per_unit_of_work` |
| `with_strictly_local_tuery_and_tommand_handlers_registered_in_their_asynchronous_forms.after_each_synchronous_execution_through_the_navigator_session_is_refused` | `with_strictly_local_tuery_and_tommand_handlers_registered_in_their_asynchronous_forms.after_each_synchronous_execution_through_the_navigator_session_is_rejected` |
| `with_a_synchronous_participation_handler_registered_before_an_asynchronous_one.after_a_synchronous_publish_through_each_publisher_is_refused` | `with_a_synchronous_participation_handler_registered_before_an_asynchronous_one.after_a_synchronous_publish_through_each_publisher_is_rejected` |
| `Engine.FirstServiceResolvedIntoHandlers` | `Engine.FirstHandlerDependency` |
| `Engine.SecondServiceResolvedIntoHandlers` | `Engine.SecondHandlerDependency` |
| `Engine.ThirdServiceResolvedIntoHandlers` | `Engine.ThirdHandlerDependency` |
| `Engine.FourthServiceResolvedIntoHandlers` | `Engine.FourthHandlerDependency` |
| `Engine.TommandHandledByThePlainActionOverload` | `Engine.ActionOverloadTommand` |
| `Engine.TommandHandledByTheAsyncOverload` | `Engine.AsyncOverloadTommand` |
| `Engine.TommandHandledByTheActionWithDependencyOverload` | `Engine.ActionWithDependencyOverloadTommand` |
| `Engine.TommandHandledByTheAsyncWithDependencyOverload` | `Engine.AsyncWithDependencyOverloadTommand` |
| `Engine.TommandHandledByTheCoreUnitOfWorkResolverOverload` | `Engine.UnitOfWorkResolverOverloadTommand` |
| `Engine.TueryAnsweredByThePlainOverload` | `Engine.PlainOverloadTuery` |
| `Engine.TueryAnsweredByTheOneDependencyOverload` | `Engine.OneDependencyOverloadTuery` |
| `Engine.TueryAnsweredByTheTwoDependencyOverload` | `Engine.TwoDependencyOverloadTuery` |
| `Engine.TueryAnsweredByTheThreeDependencyOverload` | `Engine.ThreeDependencyOverloadTuery` |
| `Engine.TueryAnsweredByTheFourDependencyOverload` | `Engine.FourDependencyOverloadTuery` |
| `Engine.TueryAnsweredByTheCoreAsyncOverload` | `Engine.AsyncScopeResolverOverloadTuery` |
| `whose_application_stops_the_engine_in_a_hosted_service_after_it_has_run_while_an_async_observer_still_has_published_tevents_to_observe.StopsTheEngineAsTheHostStops` | `whose_application_stops_the_engine_in_a_hosted_service_after_it_has_run_while_an_async_observer_still_has_published_tevents_to_observe.EngineShutdownService` |
| `Given_a_container_composing_a_LocalTessagingEngine.with_a_composed_observer_of_each_unit_of_works_numbered_tevents` | `Given_a_container_composing_a_LocalTessagingEngine.with_a_composed_observer_of_numbered_tevents_per_unit_of_work` |
| `Given_a_container_composing_a_LocalTessagingEngine.with_a_dynamic_observer_of_each_unit_of_works_numbered_tevents` | `Given_a_container_composing_a_LocalTessagingEngine.with_a_dynamic_observer_of_numbered_tevents_per_unit_of_work` |
| `Given_a_container_composing_a_LocalTessagingEngine.with_dynamic_observers_of_each_unit_of_works_tevents_and_of_each_tevent_and_nothing_subscribed_for_them` | `Given_a_container_composing_a_LocalTessagingEngine.with_dynamic_observers_per_unit_of_work_and_per_tevent_and_no_composed_subscriptions` |

## Tessaging integration specifications

A **known peer** retains its registered identity across host restarts. An advertisement determines which
handlers and subscriptions the endpoint retains. **Discovery** can resolve a wait for a handler until the
handler availability timeout. The external reload start is an at-least-once tommand.

| Before | After |
|---|---|
| `Tessaging.MyTueryHandledOnlyByTheLateEndpoint` | `Tessaging.LateEndpointTuery` |
| `Tessaging.MyExactlyOnceTommandHandledOnlyByTheLateEndpoint` | `Tessaging.LateEndpointExactlyOnceTommand` |
| `Given_an_exactly_once_endpoint_with_a_dynamic_observer.EndpointSubscribingToGreetingsForDynamicObservers` | `Given_an_exactly_once_endpoint_with_a_dynamic_observer.DynamicGreetingObserverEndpoint` |
| `Given_an_exactly_once_endpoint_declaration.EndpointDeclarationWhoseNameContainsADot` | `Given_an_exactly_once_endpoint_declaration.DottedNameEndpointDeclaration` |
| `Given_an_exactly_once_endpoint_declaration.EndpointDeclarationWhoseNameStartsWithADigit` | `Given_an_exactly_once_endpoint_declaration.DigitPrefixedNameEndpointDeclaration` |
| `Given_an_exactly_once_endpoint_declaration.EndpointDeclarationWhoseNameExceedsTheCap` | `Given_an_exactly_once_endpoint_declaration.OverlengthNameEndpointDeclaration` |
| `Given_an_exactly_once_endpoint_declaration.EndpointDeclarationWhoseNameIsExactlyAtTheCap` | `Given_an_exactly_once_endpoint_declaration.MaximumLengthNameEndpointDeclaration` |
| `Given_two_exactly_once_endpoints_joined_to_one_domain_database.EndpointDeclarationClaimingTheFirstNeighborsName` | `Given_two_exactly_once_endpoints_joined_to_one_domain_database.DuplicateNeighborNameDeclaration` |
| `Given_two_exactly_once_endpoints_joined_to_one_domain_database.EndpointDeclarationReclaimingTheFirstNeighborsIdUnderANewName` | `Given_two_exactly_once_endpoints_joined_to_one_domain_database.RenamedNeighborDeclaration` |
| `Tessaging.MyTommandHandledByTheSecondNeighbor` | `Tessaging.SecondNeighborTommand` |
| `Tessaging.MyReplyTommandHandledByTheFirstNeighbor` | `Tessaging.FirstNeighborReplyTommand` |
| `Given_a_client_connected_to_an_endpoint_advertising_types_the_client_does_not_map.EndpointServingATueryTheClientDoesNotMap` | `Given_a_client_connected_to_an_endpoint_advertising_types_the_client_does_not_map.ClientUnmappedTueryEndpoint` |
| `Given_a_peer_advertising_types_the_endpoint_does_not_map.EndpointMappingOnlyTheCommonTestTypes` | `Given_a_peer_advertising_types_the_endpoint_does_not_map.CommonMappingsEndpoint` |
| `Given_a_peer_advertising_types_the_endpoint_does_not_map.PeerSubscribingAlsoToATeventOfTheIntegrationTests` | `Given_a_peer_advertising_types_the_endpoint_does_not_map.IntegrationTeventSubscriber` |
| `TypeMappings.IBestEffortTeventOfTheIntegrationTests` | `TypeMappings.IIntegrationBestEffortTevent` |
| `TypeMappings.BestEffortTeventOfTheIntegrationTests` | `TypeMappings.IntegrationBestEffortTevent` |
| `TypeMappings.TueryOfTheIntegrationTests` | `TypeMappings.IntegrationTuery` |
| `TypeMappings.ITeventInterfaceNoTypeMapperMaps` | `TypeMappings.IUnmappedTevent` |
| `TypeMappings.TeventWithASupertypeNoTypeMapperMaps` | `TypeMappings.TeventWithUnmappedSupertype` |
| `LongOperations.StartForReload` | `LongOperations.StartReloadTommand` |

## Registration fixtures

The invalid registrations use a transactional handler for a non-transactional tommand or a tommand declaring
both kinds. Fixture identities follow the test types. Production identities and stored samples are unchanged.

| Before | After |
|---|---|
| `Registering_the_handler_of_a_non_transactional_typermedia_tommand.EndpointRegisteringItWithTheHandlersThatRunInAUnitOfWork` | `Registering_the_handler_of_a_non_transactional_typermedia_tommand.TransactionalRegistrationEndpoint` |
| `Registering_the_handler_of_a_non_transactional_typermedia_tommand.EndpointRegisteringATommandDeclaringBothKinds` | `Registering_the_handler_of_a_non_transactional_typermedia_tommand.DualKindTommandEndpoint` |
