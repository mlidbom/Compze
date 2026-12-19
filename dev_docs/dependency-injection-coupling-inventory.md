# Compze.DependencyInjection in an fproj of its own: what couples it to Compze

> Asked on topic [What would it take to get the dependency injection code into its own fproj?](cloyt:topic?id=c8772a2c6ee742bcb0b3f1604d80ad73),
> 2026-12-19. Measured at `76f8677d5`: the project files, the compiled assemblies read with `C-Get-AssemblyUses`, the
> source, and git history since 2026-10-20. No tests were run for this. `dev_docs/strategic/library-extraction-plan.md`
> says, today, that DI stays in Compze because "they serve Compze's frameworks, and change with them".

**The one deep entanglement is the unit of work.** DI holds Compze's unit of work, a scope paired with a
`System.Transactions` transaction. Its runner commits through `Compze.Internals.SystemBX.TransactionsBX.TransactionScopeBX`,
whose before-commit work Compze's outbox, inbox and taggregate stores register, and Tessaging and Teventive reach into
three of its internals. It can't take a copy of the transaction code: see [The unit of work](#the-unit-of-work-the-decision-the-move-needs).
Six of the ten commits that changed DI together with framework code in the last 60 days were changes to it.

**Everything else is small:** two log lines, three SystemBX helpers, two internal DI features that Tessaging and the
memory image state store use and that would be public DI API in their own right, and two test helpers.

Terms used here:

- **DI:** the six packages Compze.DependencyInjection, Compze.DependencyInjection.Autofac,
  Compze.DependencyInjection.Microsoft, Compze.DependencyInjection.Extensions.Hosting,
  Compze.DependencyInjection.Autofac.Extensions.Hosting and Compze.DependencyInjection.Microsoft.Extensions.Hosting, with
  the test sprojs Compze.DependencyInjection.Specifications and Compze.DependencyInjection.MsDiCompliance. About 3,000
  lines of shipped code and 3,700 of specifications.
- **Compze code:** every other sproj in Compze's repository.
- **The unit of work:** `Compze.DependencyInjection.Abstractions.IUnitOfWorkResolver`, `Compze.DependencyInjection.UnitOfWorkResolver`,
  `Compze.DependencyInjection.Abstractions.UnitOfWorkId`, the `ExecuteUnitOfWork` and `ExecuteUnitOfWorkAsync` runners on
  `Compze.DependencyInjection.IScopeFactoryUnitOfWorkRunner`, and internally `Compze.DependencyInjection._internal.AmbientUnitOfWork`
  and `Compze.DependencyInjection._private.RunOfAUnitOfWork`. Its design is in `src/Compze.DependencyInjection/dev_docs/unit-of-work.md`.

## What DI uses of Compze code

All of it public. No Compze code grants its internals to DI. What DI takes from Compze.Utilities (Contracts, Underscore,
Unit, Threading, SystemBX) comes as packages already.

| DI sproj | Uses, of Compze code | To cut it |
|---|---|---|
| Compze.DependencyInjection | `Compze.Internals.Logging.CompzeLogger.For` and `ILogger.Info`: two lines in `DependencyInjectionContainer.cs`, logging a clone and a child container builder | Drop the two lines |
| All but Compze.DependencyInjection.Extensions.Hosting | `Compze.Internals.SystemBX.LinqBX.EnumerableBX.ForEach` and `EnumerableBX.OfTypes`, `Compze.Internals.SystemBX.CastBX.CastTo` | Copies, as the utilities took, or the BCL |
| Compze.DependencyInjection | `TransactionScopeBX.Execute`, `TransactionScopeBX.ExecuteAsync` (three overloads), `TransactionBX.OnCommittedSuccessfully`, `TransactionBX.OnCompleted`: the unit of work | [The unit of work](#the-unit-of-work-the-decision-the-move-needs) |

## What Compze code uses of DI's internals

Compze.DependencyInjection grants its internals to Compze.Tessaging, Compze.Teventive and
Compze.Teventive.MemoryImageStateStore. Six internal members cross:

| Used by | Internal member | What it is for |
|---|---|---|
| Compze.Tessaging | `IScopeFactoryUnitOfWorkRunner.ExecuteUnitOfWorkAsync(action, transactionTimeout)` | The inbox handles a tessage in the transaction timeout its handler's registration chose. The unit of work. |
| Compze.Tessaging | `UnitOfWorkId.OfTheAmbientTransaction` | The unit of work |
| Compze.Teventive | `AmbientUnitOfWork.Of` | A taggregate store finds the unit of work that began the ambient transaction. The unit of work. |
| Compze.Tessaging | `Compze.DependencyInjection._internal.IStopBeforeDisposal`, `StopsThatPrecedeDisposal.Add` | `LocalTessagingEngine` stops first in its container's disposal, while the container can still begin scopes |
| Compze.Teventive.MemoryImageStateStore | `ComponentRegistrationWithoutInstantiationSpecCE.ResolvingFromTheRoot` | A registration declares the services its component resolves from the root through the public `IRootResolver`, so that `ContainerBuilder.Build` refuses scoped ones |

Across repositories no grant can stay: a package that uses another's internals requires its exact version, so each DI
release would force a Compze release. Each crossing becomes public DI API or leaves DI.

Within DI, Compze.DependencyInjection grants nine internal members each to the Autofac and Microsoft adapters, and
Compze.DependencyInjection.Extensions.Hosting one each to the two hosting adapters. Those stay within DI, released together.

## The unit of work: the decision the move needs

**Why DI can't take a copy of the transaction code:** `TransactionScopeBX.ExecuteAsync` does, before it commits, the work
that Compze code registered with `Compze.Internals.SystemBX.TransactionsBX.AsyncWorkBeforeCommit`: the outbox's saves
(`Outbox.SavesOfAUnitOfWork.cs`), the inbox's admissions (`Inbox.AdmissionsOfAUnitOfWork.cs`) and the taggregate store's unit
of work (`TaggregateUnitOfWork.cs`). That registry is static in Compze.Internals.SystemBX. A copy in another repository
would commit units of work without doing that work. `TransactionScopeBX` is also Compze's transaction policy: ReadCommitted,
a 45-second default timeout, a timer for timeouts .NET loses. 29 files across Compze code use it directly.

**Who uses the unit of work:** in Compze, 199 files outside DI, most in Compze.Tests.Integration (108), Compze.Tessaging
(38) and its specifications (38); Compze.Teventive (4). Outside Compze, JAStudio, with 212 uses of `IUnitOfWorkResolver`.

Two ways:

- **A, recommended: the unit of work leaves DI, into Compze code** beneath Tessaging and Teventive: Compze.Abstractions,
  which both reference, or a sproj of its own. Its three internal crossings become Compze's own business, and DI is plain
  DI, with no `System.Transactions` in it. DI then needs one public addition: a way for a runner outside it to refuse a
  synchronous run before its commit, if the run's scope needs asynchronous disposal. `ExecuteUnitOfWork` does that today
  through the DI-private `IScopeOfASynchronousRun.SealForSynchronousDisposal`. Cost: the unit of work's types change
  assembly, and likely namespace, so those 199 files and JAStudio change their usings.
- **B: the unit of work stays in DI, and the transaction code goes with it,** `TransactionScopeBX`, `TransactionBX`,
  `AsyncWorkBeforeCommit` and their private helpers, into the DI fproj or a utility package that Compze takes. For it: no
  consumer changes a using, and DI keeps a feature JAStudio uses heavily. Against it: DI would own Compze's transaction
  policy, and `AmbientUnitOfWork.Of`, `UnitOfWorkId.OfTheAmbientTransaction` and the timeout overload would become public DI
  API that serves only Compze's frameworks.

## The rest of what the move takes

1. **Cut the couplings in Compze first,** the extraction plan's step 1:
   - The unit of work, as decided above.
   - `IStopBeforeDisposal` and `StopsThatPrecedeDisposal` become public DI API, a general container feature: a singleton
     that stops first in its container's disposal, while the container can still begin scopes. It changed in three of the
     ten commits that changed DI together with framework code in the last 60 days, the latest on 2026-12-18. Settle it
     before the move.
   - `ResolvingFromTheRoot` becomes public, beside the public `IRootResolver` whose use it declares.
   - The log lines and the SystemBX helpers.
   - Three dead references: Compze.Abstractions and Compze.Internals.Logging.Serilog reference Compze.DependencyInjection,
     and Compze.DependencyInjection.Specifications references Compze.Abstractions; their compiled code uses nothing of
     either.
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

A cheaper home than a repository of its own: a release family in Compze.Utilities, whose build, CI, publishing and code
policies exist. Once the couplings are cut, DI depends on nothing but the utilities.

## How often DI changes with Compze's frameworks

47 commits changed DI's C# code from 2026-10-20 to 2026-12-19, counting C# files only:

| What else the commit changed | Commits |
|---|---:|
| Nothing: DI alone | 21 |
| Compze's tests only | 7 |
| Shipped Compze code, in a repository-wide sweep, such as SystemCE becoming SystemBX or `caf()` moving into Threading: a package upgrade after the move | 9 |
| Shipped Compze code, in one change across both: a release of DI, then of Compze, after the move | 10 |

The ten:

- **The unit of work, six:** `3f1c611b6` (the ambient unit of work, for the state store), `85d4e5b9c` (a transaction timeout of
  its own, for the inbox), `84b70ea46` (units of work say why their transaction aborted), `e66089c23`, `30e1a1b83`,
  `49a7f7df4`. With way A they stay within Compze.
- **The container's stops before disposal, three:** `0532833fe`, `fd3c52435`, `6b2e9d451`, the last two on 2026-12-18.
- **Registrations resolved from the root, one:** `7045d000e`, for the memory image state store.

So with way A, four changes in 60 days would have been two releases instead of one, three of them in the stops before
disposal, which are being worked on now.

## Who uses DI outside Compze

- **Deskmancer.Supervisor** uses DI alone, with the Microsoft adapter and Compze.Internals.Logging: a consumer of DI without
  Compze's frameworks already.
- **Deskmancer, JAStudio and Cloyt's AgentHarnesses** use DI with Compze's frameworks. JAStudio uses the unit of work heavily.
