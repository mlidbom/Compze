---
name: di-is-its-own-fproj
description: "DI is its own fproj since 2026-12-19, owned by di-head; Compze takes its packages at CompzeDependencyInjectionVersion (0.69.0-alpha, its last Compze release); the unit of work stayed in Compze as Compze.UnitOfWork; wishes go to di-head"
metadata:
  node_type: memory
  type: project
  originSessionId: db7a4cf5-4505-452a-8ece-4912574b7326
  modified: 2026-12-19T12:23:54.627Z
---

Compze.DependencyInjection, its Autofac and Microsoft adapters and their hosting adapters left Compze on 2026-12-19
(main `c25522c8a`), on Magnus's go on topic 9f7303ce50804398a68d9cab3377afe9. `C-Export-ProjectsWithHistory` copied
them, with history back to 2017 and their release tags, into the local repository `C:\Dev\Compze.DependencyInjection`.
Its owner is the raigent **di-head** (aigent:88b48016ecd681ef86052ea97d03c8a5): its GitHub repository, build, CI,
publishing and releases.

**Why:** Magnus asked what it would take; the couplings were cut first, so that only DI's public API crosses. The unit
of work "never belonged there, it is not DI" (Magnus), and the container stopping the application's components was
removed rather than made public: a component that needs a stop throws when disposed unstopped.

**How to apply, from Compze's side:**
- **Compze takes DI's packages at one explicit version,** `CompzeDependencyInjectionVersion` in
  `CompzePackagesFromOtherRepositories.props`: 0.69.0-alpha, the last release Compze made of them. DI's own first
  release comes after it. Adopting a newer DI release is a Compze change.
- **Work on DI belongs to di-head.** A bug or a wish found from Compze goes to it, with a `todo:compze:`-style comment at
  Compze's workaround. Never change DI from Compze.
- **Stayed in Compze:** Compze.UnitOfWork (the unit of work, a consumer of DI), Compze.TypeIdentifiers.DependencyInjection,
  and the DI container dimension of the test matrix, which runs Compze's suite on both containers through the packages.
- `dev_docs/dependency-injection-coupling-inventory.md` is the analysis the move followed.

Related: [[dbpool-moves-to-its-own-fproj]], [[utilities-are-their-own-fproj]].
