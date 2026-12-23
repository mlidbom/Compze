- **Building an endpoint fails when its container can't supply what a handler or an observer takes as parameters.** Such an
  endpoint started before, and the handler then failed every time it ran: an exactly-once tommand was retried for 5
  minutes, blocking those behind it, and then marked failed.
  - The error names every such handler, and the path from each component it takes to what nobody registered.
  - Only what handlers need is checked. A registered component that no handler depends on may lack anything.
  - An application with such a handler that never ran starts today, and doesn't with this version. Register what is
    missing, or don't register the handler.
  - What a handler resolves itself, such as with `unitOfWork.Resolve<T>()`, isn't checked.
  - A test that builds a large endpoint with only the components it needs can turn the check off:
    `EndpointBuilder.AllowHandlersWithMissingDependencies()`, in Compze.Tessaging.Hosting.Testing.
- **A handler that runs in a unit of work can take its `IUnitOfWorkResolver` beside its components,** at any position among
  them. That compiled before, but failed each time the handler ran, because the container can't supply a unit of work.
- **Requires Compze.DependencyInjection 0.74.0-alpha,** whose `IDependencyInjectionContainer.FindMissingServices` the
  check uses.
