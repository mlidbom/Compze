- Requires Compze.DependencyInjection 0.69.2-alpha. When the container closes during a commit,
  `IScopeFactoryUnitOfWorkRunner.ExecuteUnitOfWork` can now finish without throwing `System.ObjectDisposedException`
  after a successful commit.
