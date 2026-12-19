- Start a unit of work outside any transaction. All overloads of `IScopeFactoryUnitOfWorkRunner.ExecuteUnitOfWork`,
  `IScopeFactoryUnitOfWorkRunner.ExecuteUnitOfWorkAsync` and `IDependencyInjectionContainerUnitOfWorkRunner.ExecuteUnitOfWork`
  now throw `System.InvalidOperationException` before running the work if there is an ambient transaction, even at
  `IsolationLevel.ReadCommitted`. Joining it let the call succeed while the caller could still roll back, and let
  completion callbacks run after the scope ended. To share a unit of work, pass its `UnitOfWork.IUnitOfWorkResolver`.
