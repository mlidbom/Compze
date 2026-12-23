- **`AllowHandlersWithMissingDependencies()` now works on every `ILocalTessagingEngineBuilder`:** that of a container without an
  endpoint, whose `LocalTessagingEngine` checks its handlers' dependencies since this version, and an `EndpointBuilder`, as
  before. It moved from `EndpointBuilderTestingExtensions` to `LocalTessagingEngineBuilderTestingExtensions`. Calls on an
  endpoint's builder stay as they are, and need to be recompiled.
