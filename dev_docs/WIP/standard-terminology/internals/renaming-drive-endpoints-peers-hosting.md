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

## Hosting and network specifications

A **requester** discovers a **responder** through its registry. A tuery returns a response. A connection callback runs on client connection.
The lab specifies **response delay**, **response payload size** and **tuery timeout**. Its original command-line options and serialized properties remain unchanged.

| Before | After |
|---|---|
| `When_a_pure_client_connects_to_an_endpoint_that_breaks_each_connection.whose_asEachClientConnects_takes_a_while` | `When_a_pure_client_connects_to_an_endpoint_that_breaks_each_connection.whose_onClientConnected_takes_a_while` |
| `When_a_pure_client_connects_to_an_endpoint_that_breaks_each_connection.whose_asEachClientConnects_throws` | `When_a_pure_client_connects_to_an_endpoint_that_breaks_each_connection.whose_onClientConnected_throws` |
| `Lab.TueryAskedFromAnotherMachine` | `Lab.RemoteLabTuery` |
| `Lab.AnswerFromTheLabEndpoint` | `Lab.LabResponse` |
| `Given_two_best_effort_endpoints_in_hosts_of_their_own_each_participating_in_the_same_registry_on_a_registry_server.AskingEndpointDeclaration` | `Given_two_best_effort_endpoints_in_hosts_of_their_own_each_participating_in_the_same_registry_on_a_registry_server.RequestingEndpointDeclaration` |
| `Given_two_best_effort_endpoints_in_hosts_of_their_own_each_participating_in_the_same_registry_on_a_registry_server.AnsweringEndpointDeclaration` | `Given_two_best_effort_endpoints_in_hosts_of_their_own_each_participating_in_the_same_registry_on_a_registry_server.RespondingEndpointDeclaration` |
| `Given_two_best_effort_endpoints_in_hosts_of_their_own_each_participating_in_the_same_registry_on_a_registry_server.WhoAnswersTuery` | `Given_two_best_effort_endpoints_in_hosts_of_their_own_each_participating_in_the_same_registry_on_a_registry_server.ResponderIdentityTuery` |
| `Given_two_best_effort_endpoints_in_hosts_of_their_own_each_participating_in_the_same_registry_on_a_registry_server.Answer` | `Given_two_best_effort_endpoints_in_hosts_of_their_own_each_participating_in_the_same_registry_on_a_registry_server.ResponderIdentity` |
| `AcrossMachines.When_the_first_address_of_the_registry_servers_host_name_does_not_answer` | `AcrossMachines.When_the_first_address_of_the_registry_servers_host_name_does_not_respond` |
| `An_endpoint_declaring_the_TCP_transport.EnvironmentDeclaringTheTcpTransport` | `An_endpoint_declaring_the_TCP_transport.TcpTransportEnvironment` |
| `Hosting.CurrentTestsBestEffortEnvironment` | `Hosting.MatrixBestEffortEnvironment` |
| `Given_a_best_effort_endpoint_serving_typermedia_to_a_remote_client.EndpointDeclarationWithoutADomainDatabase` | `Given_a_best_effort_endpoint_serving_typermedia_to_a_remote_client.MissingDomainDatabaseEndpointDeclaration` |
| `Given_a_testing_host_whose_receiving_endpoint_marks_failed_each_tommand_and_tevent_it_handles.ITommandWhoseHandlerFails` | `Given_a_testing_host_whose_receiving_endpoint_marks_failed_each_tommand_and_tevent_it_handles.IFailingHandlerTommand` |
| `Given_a_testing_host_whose_receiving_endpoint_marks_failed_each_tommand_and_tevent_it_handles.TommandWhoseHandlerFails` | `Given_a_testing_host_whose_receiving_endpoint_marks_failed_each_tommand_and_tevent_it_handles.FailingHandlerTommand` |
| `Given_a_testing_host_whose_receiving_endpoint_marks_failed_each_tommand_and_tevent_it_handles.TeventWhoseHandlerFails` | `Given_a_testing_host_whose_receiving_endpoint_marks_failed_each_tommand_and_tevent_it_handles.FailingHandlerTevent` |
| `Given_a_testing_host_whose_receiving_endpoint_marks_failed_each_tommand_and_tevent_it_handles.HandlerFailedOnPurposeException` | `Given_a_testing_host_whose_receiving_endpoint_marks_failed_each_tommand_and_tevent_it_handles.IntentionalHandlerFailureException` |
| `Given_a_testing_host_with_a_tommand_held_in_its_receiving_endpoint.when_the_specification_awaits_the_endpoints_at_rest` | `Given_a_testing_host_with_a_tommand_held_in_its_receiving_endpoint.when_the_specification_awaits_no_tessages_in_flight` |
| `Given_a_testing_host_with_a_tommand_held_in_its_receiving_endpoint.when_the_wait_for_the_endpoints_at_rest_times_out` | `Given_a_testing_host_with_a_tommand_held_in_its_receiving_endpoint.when_the_wait_for_no_tessages_in_flight_times_out` |
| `Given_a_testing_host_with_two_endpoints_in_its_endpoint_registry_and_two_in_a_registry_of_the_specifications_own.EnvironmentWithADiscoveryOfItsOwn` | `Given_a_testing_host_with_two_endpoints_in_its_endpoint_registry_and_two_in_a_registry_of_the_specifications_own.CustomDiscoveryEnvironment` |
| `Given_a_testing_host_with_two_endpoints_in_its_endpoint_registry_and_two_in_a_registry_of_the_specifications_own.AskingEndpointInTheHostsEndpointRegistry` | `Given_a_testing_host_with_two_endpoints_in_its_endpoint_registry_and_two_in_a_registry_of_the_specifications_own.HostRegistryRequester` |
| `Given_a_testing_host_with_two_endpoints_in_its_endpoint_registry_and_two_in_a_registry_of_the_specifications_own.AnsweringEndpointInTheHostsEndpointRegistry` | `Given_a_testing_host_with_two_endpoints_in_its_endpoint_registry_and_two_in_a_registry_of_the_specifications_own.HostRegistryResponder` |
| `Given_a_testing_host_with_two_endpoints_in_its_endpoint_registry_and_two_in_a_registry_of_the_specifications_own.AskingEndpointInTheRegistryOfTheSpecification` | `Given_a_testing_host_with_two_endpoints_in_its_endpoint_registry_and_two_in_a_registry_of_the_specifications_own.SpecificationRegistryRequester` |
| `Given_a_testing_host_with_two_endpoints_in_its_endpoint_registry_and_two_in_a_registry_of_the_specifications_own.AnsweringEndpointInTheRegistryOfTheSpecification` | `Given_a_testing_host_with_two_endpoints_in_its_endpoint_registry_and_two_in_a_registry_of_the_specifications_own.SpecificationRegistryResponder` |
| `Given_an_exactly_once_endpoint_declaring_its_domain_database_through_the_public_backend_registrar_extensions.EnvironmentDeclaringTheDomainDatabaseThroughThePublicBackendRegistrarExtensions` | `Given_an_exactly_once_endpoint_declaring_its_domain_database_through_the_public_backend_registrar_extensions.PublicBackendRegistrarEnvironment` |
| `Given_an_exactly_once_endpoint_declaring_its_domain_database_through_the_public_backend_registrar_extensions.TommandProvingTheDeclaredPersistenceWorks` | `Given_an_exactly_once_endpoint_declaring_its_domain_database_through_the_public_backend_registrar_extensions.PersistenceProbeTommand` |
| `Given_an_exactly_once_tessaging_endpoint_declaring_no_discovery_registry.EnvironmentDeclaringNoDiscoveryRegistry` | `Given_an_exactly_once_tessaging_endpoint_declaring_no_discovery_registry.NoDiscoveryEnvironment` |
| `Given_an_exactly_once_tessaging_endpoint_declaring_no_discovery_registry.TommandTheEndpointSendsItself` | `Given_an_exactly_once_tessaging_endpoint_declaring_no_discovery_registry.SelfSentTommand` |
| `Given_an_exactly_once_tessaging_endpoint_declaring_no_discovery_registry.TommandWhoseHandlerResolvesADependency` | `Given_an_exactly_once_tessaging_endpoint_declaring_no_discovery_registry.DependencyResolvingTommand` |
| `Given_an_exactly_once_tessaging_endpoint_declaring_no_discovery_registry.TommandWhoseHandlerFails` | `Given_an_exactly_once_tessaging_endpoint_declaring_no_discovery_registry.FailingHandlerTommand` |
| `Given_an_exactly_once_tessaging_endpoint_declaring_no_discovery_registry.InRosterTommandHandlerFailure` | `Given_an_exactly_once_tessaging_endpoint_declaring_no_discovery_registry.LocalTommandHandlerFailure` |
| `Given_an_exactly_once_tessaging_endpoint_declaring_no_discovery_registry.ServiceResolvedIntoTheTommandHandler` | `Given_an_exactly_once_tessaging_endpoint_declaring_no_discovery_registry.TommandHandlerDependency` |
| `Given_two_best_effort_endpoints.EndpointDeclarationDemandingAnExactlyOnceTeventSubscription` | `Given_two_best_effort_endpoints.ExactlyOnceSubscriptionEndpointDeclaration` |
| `Given_two_best_effort_endpoints.EndpointDeclarationDemandingExactlyOnceTeventObservation` | `Given_two_best_effort_endpoints.ExactlyOnceObservationEndpointDeclaration` |
| `Given_two_best_effort_endpoints.EndpointDeclarationDemandingAnExactlyOnceTommandHandler` | `Given_two_best_effort_endpoints.ExactlyOnceTommandHandlerEndpointDeclaration` |
| `Given_two_best_effort_endpoints.EndpointDeclarationWithoutATransportProtocol` | `Given_two_best_effort_endpoints.MissingTransportEndpointDeclaration` |
| `Given_two_best_effort_endpoints.EnvironmentDeclaringNoTransportProtocol` | `Given_two_best_effort_endpoints.MissingTransportEnvironment` |
| `Given_two_best_effort_endpoints.TeventDeclaringTheExactlyOnceContract` | `Given_two_best_effort_endpoints.SampleExactlyOnceTevent` |
| `Given_two_best_effort_endpoints.TommandDeclaringTheExactlyOnceContract` | `Given_two_best_effort_endpoints.SampleExactlyOnceTommand` |
| `Given_two_best_effort_endpoints_conversing_in_typermedia.AskingEndpointDeclaration` | `Given_two_best_effort_endpoints_conversing_in_typermedia.RequestingEndpointDeclaration` |
| `Given_two_best_effort_endpoints_conversing_in_typermedia.AnsweringEndpointDeclaration` | `Given_two_best_effort_endpoints_conversing_in_typermedia.RespondingEndpointDeclaration` |
| `Given_two_best_effort_endpoints_conversing_in_typermedia.GetTheAnswerTuery` | `Given_two_best_effort_endpoints_conversing_in_typermedia.ResponderIdentityTuery` |
| `Given_two_best_effort_endpoints_conversing_in_typermedia.TueryNoEndpointServes` | `Given_two_best_effort_endpoints_conversing_in_typermedia.UnhandledTuery` |
| `Given_two_best_effort_endpoints_conversing_in_typermedia.AnswerResource` | `Given_two_best_effort_endpoints_conversing_in_typermedia.ResponderIdentityResource` |
| `Given_two_best_effort_endpoints_conversing_in_typermedia.RegisterGreetingWithAResolvedFlourishTommand` | `Given_two_best_effort_endpoints_conversing_in_typermedia.RegisterGreetingWithFlourishTommand` |
| `Given_two_best_effort_endpoints_conversing_in_typermedia.RegisterGreetingThroughTheCoreAsyncVerbTommand` | `Given_two_best_effort_endpoints_conversing_in_typermedia.AsyncRegisterGreetingTommand` |

## Lifecycle specifications

The **startup timeout** bounds discovery. A **stop failure** and a **disposal failure** can be reported separately.
A **shared endpoint identity** can have two best-effort instances during handover. The responding instance identifies itself.
Fixture-only endpoint identities follow the declarations, including those derived with `nameof`. No recorded sample uses them.

| Before | After |
|---|---|
| `EndpointStartSpecification.CurrentTestsEnvironment` | `EndpointStartSpecification.MatrixEndpointEnvironment` |
| `When_an_endpoint_of_a_host_stops_on_a_fatal_failure.SubscriberMappingOnlyTheCommonTestTypes` | `When_an_endpoint_of_a_host_stops_on_a_fatal_failure.CommonTypesOnlySubscriber` |
| `When_an_endpoint_of_a_host_stops_on_a_fatal_failure.OtherEndpointOfTheHost` | `When_an_endpoint_of_a_host_stops_on_a_fatal_failure.OtherHostedEndpoint` |
| `When_an_endpoint_of_a_host_stops_on_a_fatal_failure.PublisherMappingTheIntegrationTestTypes` | `When_an_endpoint_of_a_host_stops_on_a_fatal_failure.IntegrationTypesPublisher` |
| `When_an_endpoint_receives_a_tevent_of_a_type_it_does_not_map.SubscriberMappingOnlyTheCommonTestTypes` | `When_an_endpoint_receives_a_tevent_of_a_type_it_does_not_map.CommonTypesOnlySubscriber` |
| `When_an_endpoint_receives_a_tevent_of_a_type_it_does_not_map.PublisherMappingTheIntegrationTestTypes` | `When_an_endpoint_receives_a_tevent_of_a_type_it_does_not_map.IntegrationTypesPublisher` |
| `When_an_endpoint_stops_on_a_fatal_failure_while_its_start_waits_in_initial_discovery.SubscriberMappingOnlyTheCommonTestTypes` | `When_an_endpoint_stops_on_a_fatal_failure_while_its_start_waits_in_initial_discovery.CommonTypesOnlySubscriber` |
| `When_an_endpoint_stops_on_a_fatal_failure_while_its_start_waits_in_initial_discovery.PublisherMappingTheIntegrationTestTypes` | `When_an_endpoint_stops_on_a_fatal_failure_while_its_start_waits_in_initial_discovery.IntegrationTypesPublisher` |
| `Given_an_endpoint_whose_stop_fails_retracting_its_address.ComponentFailingToDispose` | `Given_an_endpoint_whose_stop_fails_retracting_its_address.DisposalFailingComponent` |
| `Given_an_exactly_once_endpoint_whose_placed_orders_are_observed.PlaceAnOrder` | `Given_an_exactly_once_endpoint_whose_placed_orders_are_observed.PlaceOrderTommand` |
| `InstancesOfOneEndpoint.IdentityOfBothInstances` | `EndpointInstances.SharedEndpointIdentity` |
| `InstancesOfOneEndpoint.WhichInstanceAnswersTuery` | `EndpointInstances.RespondingInstanceTuery` |
| `InstancesOfOneEndpoint.TueryOnlyTheNewerInstanceAnswers` | `EndpointInstances.NewerInstanceOnlyTuery` |
| `InstancesOfOneEndpoint.Answer` | `EndpointInstances.InstanceResponse` |
| `TwoInstancesOfABestEffortEndpoint.InstancesOfOneEndpoint` | `TwoInstancesOfABestEffortEndpoint.EndpointInstances` |
| `When_the_older_instance_stops_after_a_newer_instance_started_in_its_process.AnotherEndpointOfTheInstancesProcessDeclaration` | `When_the_older_instance_stops_after_a_newer_instance_started_in_its_process.AdditionalEndpointDeclaration` |
| `When_the_older_instance_stops_after_a_newer_instance_started_in_its_process.TueryOnlyAnotherEndpointOfTheInstancesProcessAnswers` | `When_the_older_instance_stops_after_a_newer_instance_started_in_its_process.AdditionalEndpointOnlyTuery` |
| `When_a_host_starts_two_endpoints_whose_work_when_claimed_may_throw.TheFirst` | `When_a_host_starts_two_endpoints_whose_work_when_claimed_may_throw.FirstEndpoint` |
| `When_a_host_starts_two_endpoints_whose_work_when_claimed_may_throw.TheSecond` | `When_a_host_starts_two_endpoints_whose_work_when_claimed_may_throw.SecondEndpoint` |
| `When_an_exactly_once_endpoint_whose_own_container_holds_the_test_databases_is_disposed.EndpointHoldingTheTestDatabases` | `When_an_exactly_once_endpoint_whose_own_container_holds_the_test_databases_is_disposed.DatabaseOwningEndpoint` |
| `When_an_exactly_once_endpoint_whose_own_container_holds_the_test_databases_is_disposed.CurrentTestsEnvironment` | `When_an_exactly_once_endpoint_whose_own_container_holds_the_test_databases_is_disposed.MatrixEndpointEnvironment` |
| `EndpointLifecycle.When_discovery_is_waiting_for_a_peers_answer` | `EndpointLifecycle.When_discovery_is_waiting_for_a_peers_response` |
| `When_the_second_endpoint_of_a_host_fails_to_start_once_the_first_has_started.TheSecond` | `When_the_second_endpoint_of_a_host_fails_to_start_once_the_first_has_started.SecondEndpoint` |
| `When_the_token_of_a_start_is_cancelled.while_an_exactly_once_endpoints_start_waits_in_initial_discovery_for_a_peers_answer` | `When_the_token_of_a_start_is_cancelled.while_an_exactly_once_endpoints_start_waits_in_initial_discovery_for_a_peers_response` |
| `When_the_token_of_a_start_is_cancelled.while_a_host_starts_an_endpoint_that_has_started_and_one_that_waits_in_initial_discovery_for_a_peers_answer` | `When_the_token_of_a_start_is_cancelled.while_a_host_starts_an_endpoint_that_has_started_and_one_that_waits_in_initial_discovery_for_a_peers_response` |

## Process handover specifications

The **vocab storage endpoint** records what its claim callback loaded. A **handover request callback** can be held, canceled or failed independently of startup and disposal.
An **append attempt gate** counts each handling attempt. The **requester** waits for the previous process to release its lock.

| Before | After |
|---|---|
| `EndpointHandOver.ComponentWhoseDisposalPassesThroughAGate` | `EndpointHandOver.GatedDisposable` |
| `EndpointHandOver.AppendToTheMeaning` | `EndpointHandOver.AppendMeaningTommand` |
| `EndpointHandOver.TheMeaningOfTheVocab` | `EndpointHandOver.VocabMeaningTuery` |
| `EndpointHandOver.TheVocabsMeaning` | `EndpointHandOver.VocabMeaningResource` |
| `EndpointHandOver.VocabKeeper` | `EndpointHandOver.VocabStorageEndpoint` |
| `EndpointHandOver.VocabKeeperInstance` | `EndpointHandOver.VocabEndpointInstance` |
| `that_hands_over_between_processes.when_another_instance_that_hands_over_starts_and_the_firsts_work_when_asked_to_hand_over_changes_the_meaning_sends_itself_an_append_and_is_held` | `that_hands_over_between_processes.when_another_instance_that_hands_over_starts_and_the_firsts_handover_request_callback_changes_the_meaning_sends_itself_an_append_and_is_held` |
| `that_hands_over_between_processes.when_another_instance_that_hands_over_starts_and_the_firsts_work_when_asked_to_hand_over_throws_while_a_component_of_its_container_is_slow_to_dispose` | `that_hands_over_between_processes.when_another_instance_that_hands_over_starts_and_the_firsts_handover_request_callback_throws_while_a_component_of_its_container_is_slow_to_dispose` |
| `that_hands_over_between_processes.when_another_instance_that_hands_over_waiting_two_seconds_starts_and_the_firsts_work_when_asked_to_hand_over_waits_for_its_token_to_be_cancelled` | `that_hands_over_between_processes.when_another_instance_that_hands_over_waiting_two_seconds_starts_and_the_firsts_handover_request_callback_waits_for_its_token_to_be_cancelled` |
| `that_hands_over_between_processes.when_the_first_is_stopped_while_its_work_when_asked_to_hand_over_runs_and_the_stops_token_is_cancelled_a_second_later` | `that_hands_over_between_processes.when_the_first_is_stopped_while_its_handover_request_callback_runs_and_the_stops_token_is_cancelled_a_second_later` |
| `that_hands_over_between_processes.when_a_third_instance_that_hands_over_asks_for_the_endpoint_while_another_is_held_in_its_work_when_claimed` | `that_hands_over_between_processes.when_a_third_instance_that_hands_over_requests_the_endpoint_while_another_is_held_in_its_work_when_claimed` |
| `that_does_not_hand_over_between_processes.when_another_instance_that_hands_over_asks_and_a_third_that_hands_over_waiting_two_seconds_starts_while_it_asks` | `that_does_not_hand_over_between_processes.when_another_instance_that_hands_over_requests_handover_and_a_third_that_hands_over_waiting_two_seconds_starts_while_that_request_is_active` |
| `Given_a_running_instance_of_an_endpoint_that_hands_over_and_a_peer_that_asks_it_for_its_vocabs_meaning.when_the_second_starts_and_the_peer_asks_the_first_for_the_meaning_while_the_firsts_work_when_asked_to_hand_over_is_held` | `Given_a_running_instance_of_an_endpoint_that_hands_over_and_a_peer_that_requests_its_vocabs_meaning.when_the_second_starts_and_the_peer_requests_the_meaning_from_the_first_while_the_firsts_handover_request_callback_is_held` |
| `EndpointHandOver.Given_a_running_instance_of_an_endpoint_that_hands_over_and_a_peer_that_asks_it_for_its_vocabs_meaning` | `EndpointHandOver.Given_a_running_instance_of_an_endpoint_that_hands_over_and_a_peer_that_requests_its_vocabs_meaning` |
| `EndpointHandOver.Given_a_running_instance_of_an_endpoint_keeping_a_vocab_in_its_memory_image_state_store` | `EndpointHandOver.Given_a_running_instance_of_an_endpoint_storing_a_vocab_in_its_memory_image_state_store` |

## Fixture identities and specification namespaces

| Before | After |
|---|---|
| `Administration.TommandWhoseDeserializedIdentityCannotBeRead` | `Administration.InvalidDeserializedIdentityTommand` |
| `ISampleTevent.DeclaringTheExactlyOnceContract` | `ISampleTevent.RequiringExactlyOnceDelivery` |
| `ISampleTevent.WhoseHandlerFails` | `ISampleTevent.WithFailingHandler` |
| `Specifications.EndpointsThatFailTheirConnections` | `Specifications.ConnectionFailingEndpoints` |
| `Tessaging.EndpointHandOver` | `Tessaging.ProcessHandover` |
| `EndpointLifecycle.TwoInstancesOfABestEffortEndpoint` | `EndpointLifecycle.BestEffortEndpointInstances` |

The mapped type ids remain unchanged when a specification type moves. The command-line switches, process output read by other processes, receipt pipe and serialization members retain their spellings.

## Cross-process specifications

A **host process** and **specification process** exchange tessages through a **shared registry**. The host reports readiness, endpoint discovery and shutdown through the existing console protocol.
The **attempt numbers** sent on the receipt pipe are still the current and previous handling attempt numbers, in order.

| Before | After |
|---|---|
| `ConnectionAccepting.SystemCallsOfThisArchitecture` | `ConnectionAcceptanceFilter.ArchitectureSystemCalls` |
| `EndpointHostProcess.ConnectionAccepting` | `EndpointHostProcess.ConnectionAcceptanceFilter` |
| `EndpointHostProcess.ExternalStepInTheHostProcess` | `EndpointHostProcess.ExternalStepTommand` |
| `EndpointHostProcess.TommandSentToTheEndpointHostProcess` | `EndpointHostProcess.HostProcessTommand` |
| `EndpointHostProcess.TommandSentBackToTheSpecificationProcess` | `EndpointHostProcess.SpecificationReplyTommand` |
| `EndpointHostProcess.BestEffortTeventPublishedByTheSpecificationProcess` | `EndpointHostProcess.SpecificationProcessTevent` |
| `EndpointHostProcess.BestEffortTeventPublishedByTheEndpointHostProcess` | `EndpointHostProcess.HostProcessReplyTevent` |
| `EndpointHostProcess.TueryAskedByTheSpecificationProcess` | `EndpointHostProcess.HostEndpointIdentityTuery` |
| `EndpointHostProcess.AnswerToTheTueryAskedByTheSpecificationProcess` | `EndpointHostProcess.ResponderIdentity` |
| `EndpointHostProcess.TommandWithAResultPostedByTheSpecificationProcess` | `EndpointHostProcess.HostProcessResultTommand` |
| `EndpointHostProcess.ResultOfTheTommandPostedByTheSpecificationProcess` | `EndpointHostProcess.HostProcessTommandResult` |
| `EndpointHostProcess.VoidTommandPostedByTheSpecificationProcess` | `EndpointHostProcess.HostProcessVoidTommand` |
| `EndpointHostProcess.TueryTheEndpointHostProcessNeverAnswers` | `EndpointHostProcess.NonRespondingHostTuery` |
| `EndpointHostProcess.NumberedTeventPublishedByTheEndpointHostProcess` | `EndpointHostProcess.NumberedHostProcessTevent` |
| `EndpointHostProcess.TueryTheSpecificationProcessAnswers` | `EndpointHostProcess.SpecificationReadinessTuery` |
| `EndpointHostProcess.TueryAskingWhichProcessAnswers` | `EndpointHostProcess.RespondingProcessTuery` |
| `Program.EndpointWithATommandRunner` | `Program.TommandRunnerEndpoint` |
| `Program.EnvironmentBindingTheSharedDatabase` | `Program.SharedDatabaseEnvironment` |
| `Program.TheSharedDatabase` | `Program.SharedDatabase` |
| `Given_a_separate_process_hosting_a_distributed_tessaging_endpoint_discovered_through_a_shared_interprocess_registry.EnvironmentParticipatingInTheSharedRegistry` | `Given_a_separate_process_hosting_a_distributed_tessaging_endpoint_discovered_through_a_shared_interprocess_registry.SharedRegistryEnvironment` |
| `Given_a_separate_process_hosting_a_typermedia_endpoint_discovered_through_a_shared_interprocess_registry.EnvironmentDiscoveringThroughTheSharedRegistry` | `Given_a_separate_process_hosting_a_typermedia_endpoint_discovered_through_a_shared_interprocess_registry.SharedRegistryDiscoveryEnvironment` |
| `Given_a_separate_process_hosting_an_endpoint_discovered_through_a_shared_interprocess_registry.EnvironmentParticipatingInTheSharedRegistry` | `Given_a_separate_process_hosting_an_endpoint_discovered_through_a_shared_interprocess_registry.SharedRegistryEnvironment` |
| `Given_a_separate_process_hosting_an_endpoint_that_a_client_looks_up_in_a_shared_interprocess_registry.LookUpOfTheEndpoint` | `Given_a_separate_process_hosting_an_endpoint_that_a_client_looks_up_in_a_shared_interprocess_registry.EndpointLookup` |
| `that_hands_over_to_a_successor_within_three_seconds_that_never_starts.when_a_client_looks_the_endpoint_up_during_the_hand_over` | `that_hands_over_to_a_successor_within_three_seconds_that_never_starts.when_a_client_looks_the_endpoint_up_during_the_handover` |
| `Given_a_started_exactly_once_tessaging_endpoint_with_an_interprocess_registry_announcer.EnvironmentAlsoAnnouncingTo` | `Given_a_started_exactly_once_tessaging_endpoint_with_an_interprocess_registry_announcer.AdditionalAnnouncerEnvironment` |
| `Given_an_exactly_once_endpoints_database_shared_with_another_process.TheEndpointInThisProcess` | `Given_an_exactly_once_endpoints_database_shared_with_another_process.LocalEndpoint` |
| `Given_two_hosts_sharing_an_interprocess_registry_where_the_receiving_host_starts_last.EnvironmentParticipatingInTheSharedRegistry` | `Given_two_hosts_sharing_an_interprocess_registry_where_the_receiving_host_starts_last.SharedRegistryEnvironment` |
| `Given_two_hosts_sharing_an_interprocess_registry_where_the_receiving_host_starts_last.TommandDiscoveredThroughReconciliation` | `Given_two_hosts_sharing_an_interprocess_registry_where_the_receiving_host_starts_last.ReconciliationTommand` |
| `When_a_newer_instance_of_a_best_effort_endpoint_starts_in_another_process_while_the_older_instance_runs.AskingEndpointDeclaration` | `When_a_newer_instance_of_a_best_effort_endpoint_starts_in_another_process_while_the_older_instance_runs.RequestingEndpointDeclaration` |
| `When_a_publisher_hands_over_from_one_process_to_another_while_the_subscriber_handles_a_tevent_of_the_old_process.EnvironmentParticipatingInTheSharedRegistry` | `When_a_publisher_hands_over_from_one_process_to_another_while_the_subscriber_handles_a_tevent_of_the_old_process.SharedRegistryEnvironment` |
| `When_another_process_holds_the_registry_mutex.TheOtherProcess` | `When_another_process_holds_the_registry_mutex.MutexHolderProcess` |
