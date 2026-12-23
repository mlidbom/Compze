- **`EndpointBuilder.AllowHandlersWithMissingDependencies()` lets a test build an endpoint whose container can't supply what
  some of its handlers take as parameters.** Building such an endpoint fails since this version. The method is for a test
  that builds an application's whole endpoint, and registers only the components that the part it tests needs. A handler
  that lacks something fails when it runs, as before.
