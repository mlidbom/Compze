- **A container no longer stops singletons as the first step of its disposal.** Stopping what runs in the background,
  such as Compze.Tessaging's engine, is the application's shutdown, before it disposes the container. A container's
  asynchronous disposal still finishes the asynchronous disposals of the scopes of synchronous runs first, and its
  synchronous disposal still refuses while one of them is running.
