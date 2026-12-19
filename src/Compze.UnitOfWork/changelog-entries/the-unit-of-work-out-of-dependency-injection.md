- **The first release: the unit of work, out of Compze.DependencyInjection.** `IUnitOfWorkResolver`, `UnitOfWorkId` and
  the `ExecuteUnitOfWork` and `ExecuteUnitOfWorkAsync` runners moved here unchanged, into the namespace `Compze.UnitOfWork`:
  a code file that uses them needs `using Compze.UnitOfWork;`. The runners on an `IScopeFactory` are on
  `IScopeFactoryUnitOfWorkRunner`, and those on an `IDependencyInjectionContainer` on
  `IDependencyInjectionContainerUnitOfWorkRunner`. `UnitOfWorkResolver` is no longer public: a unit of work begins with
  `ExecuteUnitOfWork`.
