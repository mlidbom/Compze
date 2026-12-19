# Compze Sub-Product Structure

See also: [Product Packaging Strategy](ecosystem_strategy.md)

---

## Sub-Product Classification

### Foundation Layer
These are the lowest-level building blocks. Each is a promotable concept in its own right.

#### Contracts
> Argument validation, preconditions, postconditions.
- `Compze.Contracts`, released by Compze.Utilities.
- **Dependencies**: _(none)_
- **Status**: Already published as a separate NuGet package.

#### Functional
> Pipe forward operator, unit type, Action/Func converters, chainable extensions.
- `Compze.Underscore`, released by Compze.Utilities.
- **Dependencies**: _(none)_
- **Status**: Already published as a separate NuGet package.
- **Done since**: the `unit` type + Action/Func converters live in their own `Compze.Unit` package. **Still planned**: Rename to `Compze.Fluent` — "Functional" overpromises; the library doesn't address immutability, monads, or other FP tenets. What it provides is fluent, left-to-right chainable code.

---

### SystemCE
> Quality of life extensions and abstractions over System.* — IO, collections, LINQ, etc.

- `src/Compze.Internals.SystemCE`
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
- **Dependencies**: Contracts, Functional, SystemCE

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
- **Dependencies**: Nearly everything — Contracts, Functional, Sql, DI, Logging, SystemCE, ThreadingCE, Serialization, Testing, DbPool
- **Done since**: Teventive is extracted as a top-level sub-product (`Compze.Teventive`). Typermedia was extracted too, then deliberately re-merged (2026-07-17): `Compze.Tessaging` is the paradigm project carrying both siblings - see src/Compze.Tessaging/dev_docs/WIP/tessaging-migration-plan.md.

---

## Internal Libraries (`Compze.Internals.*`)

These are published as NuGet packages (since other Compze packages depend on them), but are **not intended as standalone offerings for external consumers**. They use the `Compze.Internals.*` naming prefix to clearly signal this. The API may change without notice. A future analyzer will prohibit client code from referencing `Compze.Internals.*` namespaces.

### Core
Core was designed around minimizing project count to avoid overloading Visual Studio. FlexRef + partial solutions solve that problem far better. **Done since**: Core has been dissolved — the taggregate/tevent interfaces live in Teventive and `Compze.Abstractions`, tommand/tuery routing in Tessaging and Typermedia.

### Sql
> The SQL plumbing that Compze's stores are built on, for building Compze components, and the domain database
> declarations that applications call. Moving to the fproj Compze.Internals (2026-12-19).

- `src/Compze.Internals.Sql.Common` — shared SQL infrastructure
- `src/Compze.Internals.Sql.MicrosoftSql`, `.MySql`, `.PostgreSql` — each engine's plumbing
- `src/Compze.Sql.MicrosoftSql`, `.MySql`, `.PostgreSql` — the domain database declarations
- `src/Compze.Sql.Testing` and each engine's `.Testing` — test databases from a DbPool
- **Dependencies**: Contracts, DependencyInjection, DbPool, Threading, the type identifiers' interner

### Serialization
> Serialization implementations. Internal — pluggable implementation detail.

- `src/Compze.Serialization.Newtonsoft` — Newtonsoft.Json serialization
- **Dependencies**: Abstractions, Newtonsoft.Json

### Logging
> Logging abstractions and Serilog implementation. Internal — the overall design is not yet settled for general use.

- `src/Compze.Internals.Logging` — abstractions
- `src/Compze.Internals.Logging.Serilog` — Serilog implementation
- **Dependencies**: Contracts, Functional, SystemCE, ThreadingCE

---

## Cross-Cutting Test Projects

These projects currently span multiple sub-products. Over time, tests should migrate to their natural homes.

| Project | Current Role | Natural Home |
|---------|-------------|-------------|
| `test/Compze.Tests.Infrastructure` | XUnit attributes, UniversalTestBase, PCT | Testing sub-product (it's test infra) |
| `test/Compze.Tests.Common` | Shared test base classes | Tessaging (depends on Tessaging.Hosting.Testing) |
| `test/Compze.Tests.Unit` | Mixed unit tests | Decompose into per-sub-product test projects |
| `test/Compze.Tests.Integration` | Integration tests | Tessaging (tests composition of the full stack) |
| `test/Compze.Tests.Performance.Internals` | Performance tests | Decompose — some Threading, some Tessaging |
| `test/Compze.Tests.CodePolicies` | Policy enforcement across all projects | Stays at root (references everything by design) |
| `test/Compze.Tests.ScratchPad` | Experimental/scratch | Stays at root |

**Strategy**: Black-box testing. Tests that compose many things belong with the sub-product doing the composing. Partial duplication across sub-products is fine.