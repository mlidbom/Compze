---
name: shared-helper-library-dependencies-are-deliberate
description: "Don't flag depending on Compze's shared helper libraries (Internals.SystemCE, Underscore, Unit, Contracts) as dependency bloat — it is the deliberate mechanism enabling both \"don't reinvent the wheel\" and \"move things where they conceptually belong\"."
metadata: 
  node_type: memory
  type: feedback
  originSessionId: 8426194a-a60c-4eb4-b40c-433b4564a1d9
---

When reviewing dependencies, do NOT recommend minimizing dependencies on the shared helper libraries — `Compze.Internals.SystemCE` (ReflectionCE/TextCE/LinqCE/ThreadingCE `caf`), `Compze.Underscore` (`__`, `_mutate`), `Compze.Unit` (`unit`), `Compze.Internals.Contracts`. These hold the small helpers that conceptually belong *on system types*, and depending on them widely across the 100+ project solution is intentional.

**Why:** The user is very big on (1) not reinventing the wheel and (2) aggressively moving things to where they conceptually belong (behavior belongs with data; logic belongs where it fits). You cannot have both unless there is a shared home for helpers-on-system-types. "Minimize internal dependencies" is in direct tension with that and is the wrong lens for this solution. This is how the solution stays readable/maintainable/extensible.

**How to apply:** Don't list depending on the helper substrate as "footprint"/bloat. What IS still legitimate to flag: (a) genuinely *dead/unused* references not transitively required (e.g. removing the unused `Compze.DependencyInjection` / `Compze.Internals.Logging` refs from Compze.Must was correct — dead code, not dep-minimization); (b) functional *subsystems* (DI, logging, transport) pulled where they don't belong; (c) genuine [[naming]]/conceptual-fit issues. NOTE: the `Compze.Internals.*` prefix is NOT one — it is a deliberate, coherent convention; do not flag it. The name plus each package's `<Description>` ("For Compze internal use only. Do not take a direct dependency on this package.") tell external app developers not to reference them directly. First-party Compze packages (Must, Tessaging, ...) depending on them directly is the sanctioned path; external consumers only ever meet them transitively, which the wording explicitly permits. The name tells the truth.
