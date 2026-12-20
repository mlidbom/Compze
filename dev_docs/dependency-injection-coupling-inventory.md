# Compze.DependencyInjection in an fproj of its own: what couples it to Compze

> Asked on topic [What would it take to get the dependency injection code into its own fproj?](cloyt:topic?id=c8772a2c6ee742bcb0b3f1604d80ad73),
> 2026-12-19. First measured at `76f8677d5`, and again at `74a89579c` after the unit of work moved out: the project files,
> the compiled assemblies read with `C-Get-AssemblyUses`, the source, and git history since 2026-10-20.
> `dev_docs/strategic/library-extraction-plan.md` says, today, that DI stays in Compze because "they serve Compze's
> frameworks, and change with them".

**Moved, 2026-12-19:** DI is an fproj of its own, and Compze takes its packages at 0.69.0-alpha: see
`dev_docs/strategic/library-extraction-plan.md`. Every blocker below was cut first, so nothing crosses between DI and
Compze but DI's public API. The rest of this document is the analysis the move followed.

**The first step:** the one deep entanglement, the unit of work, is gone. Magnus agreed that it isn't DI, and
it moved into Compze.UnitOfWork on topic [The unit of work out of DI](cloyt:topic?id=b2318e96139e4f3697d294b098327942):
`7845c0ca7`, with the three dead references dropped in `f55755060`, full CI passing. DI no longer uses `System.Transactions`.

**What is left is small:** two log lines, three SystemBX helpers, two internal DI features that Tessaging and the memory
image state store use and that would be public DI API in their own right, two test helpers, and the new repository itself.
Each has a topic of its own:

- [DI blocker: the container's stops before disposal](cloyt:topic?id=ff7b90e7c633451baa39cc6ca7bcbacd)
- [DI blocker: ResolvingFromTheRoot is internal](cloyt:topic?id=96be23b87e9446a990bd3c68daf8e138)
- [DI blocker: two log lines through Compze.Internals.Logging](cloyt:topic?id=9e7f94c814264cbdb81ab918eba99994)
- [DI blocker: three SystemBX helpers](cloyt:topic?id=247a3d1e224949bf8955d075d68fa244)
- [DI blocker: its specifications use Compze.Tests.Infrastructure](cloyt:topic?id=f2c3b8d3138a4a5fbe041d522dba0a58)
- [DI blocker: where DI goes](cloyt:topic?id=722e999019d54eb2a682b7298b19924b): a repository of its own, Magnus decided on
  2026-12-19.

Terms used here:

- **DI:** the six packages Compze.DependencyInjection, Compze.DependencyInjection.Autofac,
  Compze.DependencyInjection.Microsoft, Compze.DependencyInjection.Extensions.Hosting,
  Compze.DependencyInjection.Autofac.Extensions.Hosting and Compze.DependencyInjection.Microsoft.Extensions.Hosting, with
  the test sprojs Compze.DependencyInjection.Specifications and Compze.DependencyInjection.MsDiCompliance. About 3,000
  lines of shipped code and 3,700 of specifications before the unit of work left.
- **Compze code:** every other sproj in Compze's repository.
- **The unit of work:** `Compze.UnitOfWork.IUnitOfWorkResolver`, `Compze.UnitOfWork.UnitOfWorkId`, the `ExecuteUnitOfWork`
  and `ExecuteUnitOfWorkAsync` runners, and their internals. Its design is in [unit-of-work.md](https://github.com/mlidbom/Compze.Infrastructure/blob/main/src/Compze.UnitOfWork/dev_docs/unit-of-work.md).

## What DI uses of Compze code

All of it public. No Compze code grants its internals to DI. What DI takes from Compze.Utilities (Contracts, Underscore,
Unit, Threading, SystemBX) comes as packages already.

| DI sproj | Uses, of Compze code | To cut it |
|---|---|---|
| Compze.DependencyInjection | `Compze.Internals.Logging.CompzeLogger.For` and `ILogger.Info`: two lines in `DependencyInjectionContainer.cs`, logging a clone and a child container builder | Drop the two lines |
| All but Compze.DependencyInjection.Extensions.Hosting | `Compze.Internals.SystemBX.LinqBX.EnumerableBX.ForEach` and `EnumerableBX.OfTypes`, `Compze.Internals.SystemBX.CastBX.CastTo` | Copies, as the utilities took, or the BCL |

Before the unit of work left, Compze.DependencyInjection also used `TransactionScopeBX` and `TransactionBX` for it.

## What Compze code uses of DI's internals

None cross any longer. Compze.DependencyInjection grants its internals only to its two container adapters. The two internal
features that crossed are gone rather than made public:

- **The container's stops before its disposal,** which `LocalTessagingEngine` used: the application stops the engine before
  it disposes the container, and the engine throws when disposed unstopped. Topic
  [DI blocker: the container's stops before disposal](cloyt:topic?id=ff7b90e7c633451baa39cc6ca7bcbacd).
- **`ResolvingFromTheRoot`,** which the memory image state store used: deleted, and a scoped service now fails at the
  store's first restore. Topic [DI blocker: ResolvingFromTheRoot is internal](cloyt:topic?id=96be23b87e9446a990bd3c68daf8e138).

Across repositories no grant can stay: a package that uses another's internals requires its exact version, so each DI
release would force a Compze release. Each crossing becomes public DI API or leaves DI.

Within DI, Compze.DependencyInjection grants its internals to the Autofac and Microsoft adapters, and
Compze.DependencyInjection.Extensions.Hosting to the two hosting adapters. Those stay within DI, released together.

Before the unit of work left, three more crossed: `IScopeFactoryUnitOfWorkRunner.ExecuteUnitOfWorkAsync(action,
transactionTimeout)` and `UnitOfWorkId.OfTheAmbientTransaction`, used by Tessaging, and `IUnitOfWorkResolver.InTheAmbientTransaction`, used by
Teventive. They are Compze.UnitOfWork's internals now.

## Why the unit of work couldn't move with DI

`TransactionScopeBX.ExecuteAsync` does, before it commits, the work that Compze code registered with
`Compze.Internals.TransactionsBX.AsyncWorkBeforeCommit`: the outbox's saves (`Outbox.UnitOfWorkBatch.cs`), the
inbox's admissions (`Inbox.UnitOfWorkBatch.cs`) and the taggregate store's unit of work (`TaggregateUnitOfWork.cs`).
That registry is static in Compze.Internals.SystemBX. A copy in another repository would commit units of work without
doing that work. `TransactionScopeBX` is also Compze's transaction policy, which 29 files across Compze code use directly.
So the unit of work stays with that policy, in Compze, and DI is plain DI.

## The rest of what the move takes

1. **Cut the couplings in Compze first,** the extraction plan's step 1:
   - The two internal DI features that Tessaging and the memory image state store used: done, both removed.
   - The log lines and the SystemBX helpers.
2. **Tests:** Compze.DependencyInjection.Specifications takes from Compze.Tests.Infrastructure only
   `Compze.Tests.Infrastructure.Matrix.DIContainer`, an enum of two values, and `Compze.Tests.Infrastructure.UniversalTestBase`,
   20 lines: copies. Compze.DependencyInjection.MsDiCompliance needs nothing of Compze. `ContainerCloneBenchmarks.cs`, in
   Compze.Tests.Benchmarks, moves along. Compze's own suite keeps running on both containers, through the packages.
3. **The new repository,** as for DbPool and the utilities: `C-Export-ProjectsWithHistory`; build and CI; publishing, a
   deploy key for the shared feed and a nuget.org Trusted Publishing policy, which change outside accounts; the shared Claude
   catalog; and a code policies sproj of its own, as Compze.Utilities has, since Compze.Tests.CodePolicies stops covering DI.
4. **Compze takes the packages:** `C-Replace-ProjectsWithPackages`, a version in `CompzePackagesFromOtherRepositories.props`,
   DevScripts' `Get-PackageIdsPublishedFromOtherRepositories`, and `Compze.DependencyInjection.slnx` and
   `Compze.InternalsAndDependencyInjection.slnx` removed or reduced. DI leaves Compze's one-version release.

A release family in Compze.Utilities, whose build, CI, publishing and code policies exist, was the cheaper home. Magnus
chose a repository of its own.

## How often DI changed with Compze's frameworks

47 commits changed DI's C# code from 2026-10-20 to 2026-12-19, before the unit of work left, counting C# files only:

| What else the commit changed | Commits |
|---|---:|
| Nothing: DI alone | 21 |
| Compze's tests only | 7 |
| Shipped Compze code, in a repository-wide sweep, such as SystemCE becoming SystemBX or `caf()` moving into Threading: a package upgrade after the move | 9 |
| Shipped Compze code, in one change across both: a release of DI, then of Compze, after the move | 10 |

The ten:

- **The unit of work, six:** `3f1c611b6` (the ambient unit of work, for the state store), `85d4e5b9c` (a transaction timeout of
  its own, for the inbox), `84b70ea46` (units of work say why their transaction aborted), `e66089c23`, `30e1a1b83`,
  `49a7f7df4`. With the unit of work in Compze, such changes stay within Compze.
- **The container's stops before disposal, three:** `0532833fe`, `fd3c52435`, `6b2e9d451`, the last two on 2026-12-18.
- **Registrations resolved from the root, one:** `7045d000e`, for the memory image state store.

So, with the unit of work in Compze, four changes in 60 days would have been two releases instead of one, three of them
in the stops before disposal, which are being worked on now.

## Who uses DI outside Compze

- **Deskmancer.Supervisor** uses DI alone, with the Microsoft adapter and Compze.Internals.Logging: a consumer of DI without
  Compze's frameworks already.
- **Deskmancer, JAStudio and Cloyt's AgentHarnesses** use DI with Compze's frameworks. JAStudio uses the unit of work heavily,
  and takes Compze.UnitOfWork at its next upgrade.
