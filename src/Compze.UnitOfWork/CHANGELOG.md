# Changelog

All notable changes to Compze.UnitOfWork will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/).

## 0.77.0-alpha

- Requires Compze.DependencyInjection 0.70.0-alpha (previously 0.69.2-alpha). Upgrade any DI adapters to the same version.
  At shutdown the container reports failures of asynchronous scope cleanup it accepted. If cleanup fails after
  the container stops accepting it, DI rethrows the exception on the thread pool, which normally ends the process.
  Compze.DependencyInjection.ComponentSetExclusivityGuard is now internal.

## 0.76.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.75.0-alpha

- Start a unit of work outside any transaction. All overloads of `IScopeFactoryUnitOfWorkRunner.ExecuteUnitOfWork`,
  `IScopeFactoryUnitOfWorkRunner.ExecuteUnitOfWorkAsync` and `IDependencyInjectionContainerUnitOfWorkRunner.ExecuteUnitOfWork`
  now throw `System.InvalidOperationException` before running the work if there is an ambient transaction, even at
  `IsolationLevel.ReadCommitted`. Joining it let the call succeed while the caller could still roll back, and let
  completion callbacks run after the scope ended. To share a unit of work, pass its `UnitOfWork.IUnitOfWorkResolver`.

## 0.74.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.73.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.72.0-alpha

- When a unit of work owns its transaction, its runner can now report a failure from the Tessaging engine
  after transaction cleanup. The failure still reaches the caller of `IScopeFactoryUnitOfWorkRunner.ExecuteUnitOfWork`
  or `IScopeFactoryUnitOfWorkRunner.ExecuteUnitOfWorkAsync` after the write commits.
- Requires Compze.DependencyInjection 0.69.2-alpha. When the container closes during a commit,
  `IScopeFactoryUnitOfWorkRunner.ExecuteUnitOfWork` can now finish without throwing `System.ObjectDisposedException`
  after a successful commit.

## 0.71.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.70.1-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.70.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.69.1-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.69.0-alpha

- **The first release: the unit of work, out of Compze.DependencyInjection.** `IUnitOfWorkResolver`, `UnitOfWorkId` and
  the `ExecuteUnitOfWork` and `ExecuteUnitOfWorkAsync` runners moved here unchanged, into the namespace `Compze.UnitOfWork`:
  a code file that uses them needs `using Compze.UnitOfWork;`. The runners on an `IScopeFactory` are on
  `IScopeFactoryUnitOfWorkRunner`, and those on an `IDependencyInjectionContainer` on
  `IDependencyInjectionContainerUnitOfWorkRunner`. `UnitOfWorkResolver` is no longer public: a unit of work begins with
  `ExecuteUnitOfWork`.
