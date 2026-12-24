- **`TessageTypeDesignRules.AssertValidForSubscription(teventType)` asserts that a handler can subscribe to a tevent type:** it is an
  `ITevent`, it is an interface, and it satisfies every tessage-type design rule. It is what subscribing to the bus asserts, now
  public, for code that registers tevent handlers of its own.
