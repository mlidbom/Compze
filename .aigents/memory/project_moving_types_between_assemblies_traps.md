---
name: moving-types-between-assemblies-traps
description: "Traps when moving types between Compze's assemblies or renaming namespaces: MapTypesFromAssemblyContaining silently repoints, usings needed by cref and by extension methods, C-Create-Project reformats the .slnx"
metadata:
  node_type: memory
  type: project
  originSessionId: 6d8015cd-6a88-4763-9a9f-e933ea11de38
  modified: 2026-11-15T05:47:15.318Z
---

Found 2026-07-19, when the tessaging types were extracted from Compze.Abstractions.

- **`MapTypesFromAssemblyContaining<SomeExemplarType>()` silently repoints when the exemplar type moves to another
  assembly.** It still compiles, and fails only at runtime, with `Missing type mappings for: ...`. After any
  cross-assembly move, grep every `MapTypesFromAssemblyContaining` and check which assembly each exemplar is in now.
- **A whole-namespace rename is a safe textual replace:** the declaration, the usings and the qualified references move
  together, far cheaper than moving type by type. Write the files so that their CRLF is kept.
- **Deciding whether a file needs a using by "does the type's name appear" misses two cases:** `cref=` in doc comments
  (CS1574), and call sites of extension methods, where the declaring type's name never appears (CS1061).
- **`C-Create-Project` reformatted the whole target `.slnx`,** indentation and line endings, and put the project at the
  root instead of in a folder (2026-07-19; not checked since).

**Still open from the same effort** (checked 2026-11-15):

- `test/Compze.Abstractions.Specifications/EntityId_specification.cs` uses `TessageId` as the sibling id type that must
  not equal a `TentityId`, which makes the specification depend on Compze.Tessaging.Abstractions. A test-local sibling
  id type would be cleaner. It wasn't done, because it changes what a named specification says: Magnus hasn't decided.
- The website's tessaging docs, `src/Websites/Website/docs/tessaging/basics.md` and `semantic-routing.md`, still use
  the dead ServiceBus vocabulary.

The effort itself is done and merged into main: UnitOfWork as a first-class concept, durable peer topology, and the
tessaging re-merge migration. Its design documents are in `src/Compze.Tessaging/dev_docs/DONE/`.
