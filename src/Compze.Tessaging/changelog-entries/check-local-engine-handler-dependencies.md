- **A container with a `LocalTessagingEngine` and no endpoint now checks too that it can supply what its handlers and
  observers take as parameters,** as building an endpoint has since 0.103.0-alpha. Without the check, a handler that takes a
  component nobody registered failed only when it ran.
  - The check runs the first time the engine is used: when anything in the container publishes a tevent, navigates, creates a
    dynamic observer or resolves the `ILocalTessagingEngine`, whichever handler that concerns. If something is missing, that
    fails, and so does each later use.
  - The error names every such handler, and the path from each component it takes to what nobody registered.
  - An application with such a handler that never ran works today, and doesn't with this version. Register what is missing,
    or don't register the handler.
  - A test that declares all of an application's handlers, but registers only some of its components, can turn the check
    off: `AllowHandlersWithMissingDependencies()`, in Compze.Tessaging.Hosting.Testing, now works on the engine's builder too.
