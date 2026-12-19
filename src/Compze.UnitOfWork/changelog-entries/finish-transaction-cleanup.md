- When a unit of work owns its transaction, its runner can now report a failure from the Tessaging engine
  after transaction cleanup. The failure still reaches the caller of `IScopeFactoryUnitOfWorkRunner.ExecuteUnitOfWork`
  or `IScopeFactoryUnitOfWorkRunner.ExecuteUnitOfWorkAsync` after the write commits.
