# Changelog

All notable changes to Compze.UnitOfWork will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/).

## 0.72.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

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
