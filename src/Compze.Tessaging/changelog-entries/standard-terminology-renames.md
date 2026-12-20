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
