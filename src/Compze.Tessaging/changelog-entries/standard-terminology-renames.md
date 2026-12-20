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
