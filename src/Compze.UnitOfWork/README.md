# Compze.UnitOfWork

Compze's unit of work, for [Compze](https://github.com/mlidbom/Compze).

## What is Compze?

Compze is a .NET framework for building expressive domains through **Teventive programming** and **Typermedia APIs**. [Learn more](https://compze.net/)

## What's in this package?

A unit of work is one dependency injection scope paired with one `System.Transactions` transaction, begun and completed
together, so everything executed within it either commits as a whole or rolls back as a whole. Compze's frameworks run
tommand handlers, participation handlers and exactly-once inbox processing in units of work.

### Running a unit of work

```csharp
container.ExecuteUnitOfWork(unitOfWork =>
{
    var repo = unitOfWork.Resolve<IUserRepository>();
    repo.Save(user);
}); // Transaction committed, scope disposed

await container.ScopeFactory.ExecuteUnitOfWorkAsync(async unitOfWork =>
    await unitOfWork.Resolve<IUserRepository>().SaveAsync(user));
```

Start the unit of work **outside any transaction**. Both runners throw `System.InvalidOperationException` before
running your work if a transaction is already open, even at `IsolationLevel.ReadCommitted`. The unit of work owns
the commit so success means the transaction committed and completion callbacks run while its scope is still open.
To do more work in the same unit of work, pass its `UnitOfWork.IUnitOfWorkResolver` on to that code.

For work that changes nothing, such as a query, use Compze.DependencyInjection's `IScopeFactoryCE.ExecuteInIsolatedScope`
for a scope with no transaction of its own.

### Core abstractions

- **`IUnitOfWorkResolver`** — An `IScopeResolver` whose scope is paired with an ambient transaction: a unit of work.
  Never resolvable from the container: only the code that begins the unit of work grants the typing. Also the unit of
  work's handle: `Id`, a value-equal `UnitOfWorkId`, and the completion hooks `OnCommittedSuccessfully` and `OnCompleted`.
- **`IScopeFactoryUnitOfWorkRunner`** — `ExecuteUnitOfWork` and `ExecuteUnitOfWorkAsync` on an `IScopeFactory`.
- **`IDependencyInjectionContainerUnitOfWorkRunner`** — `ExecuteUnitOfWork` on an `IDependencyInjectionContainer`.

### Components that need asynchronous disposal

Use `ExecuteUnitOfWorkAsync` for a unit of work that might resolve a component implementing only
`System.IAsyncDisposable`. The synchronous `ExecuteUnitOfWork` checks its scope before commit: if the scope needs
asynchronous disposal, the transaction rolls back and the runner throws. A completion callback that first requests an
async-only component fails at resolution. An already committed transaction stays committed.

## Installation

```shell
dotnet add package Compze.UnitOfWork
```

## Related packages

| Package | Description |
|---------|-------------|
| [Compze.DependencyInjection](https://www.nuget.org/packages/Compze.DependencyInjection) | The dependency injection abstraction whose scopes units of work run in |
| [Compze.DependencyInjection.Microsoft](https://www.nuget.org/packages/Compze.DependencyInjection.Microsoft) | Microsoft DI integration |
| [Compze.DependencyInjection.Autofac](https://www.nuget.org/packages/Compze.DependencyInjection.Autofac) | Autofac integration |

## License

Apache-2.0
