- **Fixed: an endpoint's stop could fail when a subscription notification handler failed just as the stop cancelled it.** If a
  handler registered with `IBestEffortSubscriptionNotifications.OnDeliveryStartedOrResumedFrom` ended with an exception other
  than the cancellation, stopping or disposing the endpoint threw it. It is now logged, and the endpoint's next start runs the
  handler again.
