- **Fixed: work that a callback of an endpoint started and left running could fail once the endpoint stopped,** with the
  `InvalidOperationException` "The current TransactionScope is already complete". It failed wherever it began a unit of work
  or read the ambient transaction. This concerned:
  - the handlers registered with `IBestEffortSubscriptionNotifications.OnDeliveryStartedOrResumedFrom`, such as one that starts
    a monitor. The monitor's next read of a store could fail once the endpoint had stopped, before it was disposed;
  - the work declared with `ExactlyOnceEndpointBuilder.OnHandoverRequested`.

  Compze ran both inside a `TransactionScope` of its own, which whatever they started inherited. They now run inside none.
  They no longer see the `AsyncLocal<T>` values of the code that built or started the endpoint either.
