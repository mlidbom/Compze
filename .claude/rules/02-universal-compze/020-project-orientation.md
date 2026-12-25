# Project orientation

> **Alpha, with real data at its consumers.** Compze's packages are in alpha, and there are **no
> backward-compatibility constraints**: any public API, format, identifier, schema or behavior may change when
> there is good reason. Optimize for the best long-term design, never hedge for migration safety. But stored
> data exists: Cloyt and JAStudio store their data through Compze, and migrate when Compze breaks it. So a
> change that breaks what is stored, or what processes on different builds send each other, is made knowingly,
> and its changelog entry says what it breaks, so that the consumers can migrate. (Code must still build and
> the full test suite must still pass.)

## What Compze is

A .NET framework for building expressive domains through:

- **Teventive programming**: Type-routed events — tevents, also called "Semantic Events" — that leverage
  .NET type compatibility for elegant event modeling. Tevents use interface inheritance for type-based
  routing — e.g. `IUserImported : IUserRegistered : IUserTevent : ITaggregateTevent` — and subscribers
  receive every tevent compatible with their subscribed type through the type hierarchy.
- **Typermedia APIs**: Type-based message routing that extends hypermedia principles with .NET types.

## Tech stack

- **Language**: C# (.NET 11; `global.json` at the repository root pins the SDK)
- **Testing**: xUnit v3 (via `Compze.xUnit`, `Compze.xUnitBDD`, `Compze.xUnitMatrix`)
- **Build System**: MSBuild (.NET SDK), solution file: `Compze.AllProjects.slnx`
- **References**: `ProjectReference` between Compze's own projects, and `PackageReference` to the other fprojs' packages, at the
  versions `CompzePackagesFromOtherRepositories.props` sets
- **Dependency Injection**: Pluggable (Microsoft DI, Autofac)
- **Persistence**: Pluggable (SQL Server, PostgreSQL, MySQL)
- **Serialization**: Compze's serializer, on System.Text.Json
- **Transport**: Pluggable (named pipes, TCP)
- **Documentation**: Compze's pages on compze.net, in `_docs/` folders; the repository mlidbom/Compze.Website builds the site
- **Development Tools**: PowerShell module (`DevScripts/Compze.psm1`)

## Documentation

- Docs are co-located: they live in `_docs/` folders next to the code they document. See
  `src/Documentation-CoLocation.README.md`.
- Claude config: shared standards arrive via `.claude-shared/`, a git worktree of the machine's one clone of
  the catalog, selected per project by symlinks under `.claude/` — start at [.claude/rules/README.txt](../README.txt).
