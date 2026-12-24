- **Fixed: an endpoint started inside a `TransactionScope` that suppresses the transaction could stop on a fatal failure,** "The
  current TransactionScope is already complete", once the scope had ended. Everything the start set going belonged to the scope,
  the endpoint's handlers included. A start now leaves the caller's scope behind.
- **The callbacks of `IBestEffortSubscriptionNotifications.OnDeliveryStartedOrResumedFrom` and
  `ExactlyOnceEndpointBuilder.OnHandoverRequested` see the `AsyncLocal<T>` values of the code that built or started the endpoint
  again,** as before 0.106.0-alpha. In that version, a test framework that finds the current test through such a value, as xUnit
  does, lost what those callbacks logged. They still run inside no `TransactionScope`.
