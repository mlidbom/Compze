# Compze Sub-Product Structure

See also: [Product Packaging Strategy](ecosystem_strategy.md)

---

## Sub-Product Classification

### Foundation Layer
These are the lowest-level building blocks. Each is a promotable concept in its own right.

#### Contracts
> Argument validation, preconditions, postconditions.
- `Compze.Internals.Contracts`, released by Compze.Utilities. It was the public package `Compze.Contracts` up to 0.8.0.
- **Dependencies**: _(none)_
- **Status**: Published as NuGet package (internal).

#### Functional
> Pipe forward operator, unit type, Action/Func converters, chainable extensions.
- `Compze.Underscore`, released by Compze.Utilities.
- **Dependencies**: _(none)_
- **Status**: Already published as a separate NuGet package.
- **Done since**: the `unit` type + Action/Func converters live in their own `Compze.Unit` package. **Still planned**: Rename to `Compze.Fluent` — "Functional" overpromises; the library doesn't address immutability, monads, or other FP tenets. What it provides is fluent, left-to-right chainable code.

---

### SystemBX
> Quality of life extensions and abstractions over System.* — IO, collections, LINQ, etc.

- `Compze.Internals.SystemBX`, released by Compze.Infrastructure since 2026-12-24.
- **Dependencies**: Contracts, Functional
- **Status**: Published as NuGet package (internal).
- **Done since**: `MachineWideSharedObject` moved out and grew into its own sub-product — `IInterprocessObject`, first in Compze.InterprocessObject and since 2026-11-26 in Compze.Threading.Interprocess.

---

### Threading
> Thread safety made easy and reliable.

Compze.Utilities releases three threading packages.

- `Compze.Threading` — in-process synchronization, including IMonitor.
- `Compze.Threading.Interprocess` — synchronization across processes, including IProcessLock and IInterprocessObject.
- `Compze.Threading.Testing` — testing utilities for threading code.
- **Done since**: the interprocess-object candidate shipped as its own sub-product, `Compze.InterprocessObject` (+ `Compze.InterprocessObject.MemoryPack`), and on 2026-11-26 moved into `Compze.Threading.Interprocess`, beside the `IAwaitableProcessShared<T>` it extends (+ `Compze.Threading.Interprocess.MemoryPack`, retired on 2026-11-28 as unused: the built-in JSON serializer covers it).
- **Dependencies**: Contracts, Functional, SystemBX

---

### DependencyInjection
> Minimalistic DI library abstraction layer removing complexity and DI "magic" while making swapping out components in testing a first class supported concern.

An fproj of its own since 2026-12-19, at mlidbom/Compze.DependencyInjection: Compze.DependencyInjection, its Microsoft
and Autofac container adapters, and an `.Extensions.Hosting` adapter for each. Compze takes them as packages.

---

### TypeIdentifiers
> Type ids: the GUIDs by which types are stored and sent, which survive renaming and moving the types.

An fproj of its own since 2026-12-19, at mlidbom/Compze.TypeIdentifiers: Compze.TypeIdentifiers, with its analyzer and
code fix, its DI registration, and the type-id interner with its SQL Server, MySQL and PostgreSQL layers. Compze takes
them as packages.

---

### Testing
> Test infrastructure, assertion libraries, xUnit integration.

Compze.Utilities releases `Compze.Must` for assertions, and the `Compze.xUnit`, `Compze.xUnitBDD` and
`Compze.xUnitMatrix` packages for xUnit integration, BDD specifications and matrix testing.

---

### DbPool
> Cross-process test database pooling with pluggable SQL providers.

Compze.DbPool releases the pool, its SQL Server, MySQL and PostgreSQL providers, the service client and
the `compze-dbpool-service` tool. Compze's tests borrow databases through the provider packages.

---

### Tessaging
> Type-based messaging (Typermedia) + Teventive programming.

This is the largest sub-product, and the one that composes everything else.

- `src/Compze.Tessaging` — messaging infrastructure
- `src/Compze.Teventive.TeventStore` — the tevent store
- `src/Compze.Tessaging.Hosting.Testing` — testing host
- **Dependencies**: Nearly everything — Contracts, Functional, Sql, DI, Logging, SystemBX, ThreadingBX, Serialization, Testing, DbPool
- **Done since**: Teventive is extracted as a top-level sub-product (`Compze.Teventive`). Typermedia was extracted too, then deliberately re-merged (2026-07-17): `Compze.Tessaging` is the paradigm project carrying both siblings - see src/Compze.Tessaging/dev_docs/DONE/tessaging-migration-plan.md.

---

## Internal Libraries (`Compze.Internals.*`)

These are published as NuGet packages (since other Compze packages depend on them), but are **not intended as standalone offerings for external consumers**. They use the `Compze.Internals.*` naming prefix to clearly signal this. The API may change without notice. A future analyzer will prohibit client code from referencing `Compze.Internals.*` namespaces.

### Core
Core was designed around minimizing project count to avoid overloading Visual Studio. **Done since**: Core has been dissolved — the taggregate/tevent interfaces live in Teventive and `Compze.Abstractions`, tommand/tuery routing in Tessaging and Typermedia.

### Sql and Logging: the fproj Compze.Infrastructure
> For building Compze components: the SQL plumbing Compze's stores are built on, the domain database declarations that
> applications call, their test databases, and Compze's logging. Their own fproj since 2026-12-19, `mlidbom/Compze.Infrastructure`,
> named Compze.Internals until its rename that evening.
> Compze takes SQL at `CompzeInternalsSqlVersion` and Logging at `CompzeInternalsLoggingVersion`.

### Serialization
> Serialization implementations. Internal — pluggable implementation detail.

- `src/Compze.Serialization.Newtonsoft` — Newtonsoft.Json serialization
- **Dependencies**: Abstractions, Newtonsoft.Json

---

## Cross-Cutting Test Projects

These projects currently span multiple sub-products. Over time, tests should migrate to their natural homes.

| Project | Current Role | Natural Home |
|---------|-------------|-------------|
| `test/Compze.Tests.Infrastructure` | The neutral part of the test infrastructure: XUnit attributes, UniversalTestBase, PCT. Uses no part of Compze | Each fproj has its own copy |
| `test/Compze.Tessaging.Tests.Infrastructure` | Tessaging's part: endpoint hosts, clients, registries, stand-ins for peers. Uses no store | Tessaging |
| `test/Compze.Tests.Common` | The stores' part: the tevent store's and the document db's layers, and what their tests share | Teventive and the document db |
| `test/Compze.Tests.Unit` | Mixed unit tests | Decompose into per-sub-product test projects |
| `test/Compze.Tessaging.IntegrationSpecifications` | Tessaging's integration specifications, with no store | Tessaging |
| `test/Compze.Tests.Integration` | The stores' integration tests, some with endpoints | Teventive and the document db |
| `test/Compze.Tessaging.PerformanceSpecifications` | Tessaging's performance tests | Tessaging |
| `test/Compze.Tests.Performance.Internals` | The other performance tests | Decompose — the stores', and some of Compze.Threading's and Compze.Internals.SystemBX's |
| `test/Compze.Tests.CodePolicies` | Policy enforcement across all projects | Stays at root (references everything by design) |
| `test/Compze.Tests.ScratchPad` | Experimental/scratch | Stays at root |

**Strategy**: Black-box testing. Tests that compose many things belong with the sub-product doing the composing. Partial duplication across sub-products is fine.