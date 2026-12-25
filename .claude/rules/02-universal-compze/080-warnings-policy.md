# Warnings: fix the problem instead of suppressing the warning

**Fixing warnings well is always welcome.** This rule exists to prevent *suppressing* warnings instead of
fixing what they point at — pragma disables, `// ReSharper disable`, attribute suppressions, severity
downgrades, or a lazy refactoring whose only purpose is to evade the analyzer.

- The default response to a warning: understand what it indicates and fix the real problem.
- Suppression is the rare exception, justified only when the inspection genuinely doesn't apply to the code
  — never because the proper fix requires work. If you believe a suppression is right, propose it and let
  the user decide.
- Every suppression has its rationale **on the same line as the directive** — never on a separate comment
  line above it:
  - ReSharper: `// ReSharper disable once SomeInspection <rationale>` (same for the block form).
  - Roslyn/CA: `#pragma warning disable CAxxxx // <rationale>`.
- **Never enable `<TreatWarningsAsErrors>`.** It pressures contributors and AIs toward whatever silences the
  analyzer fastest to make the build succeed — it causes exactly the suppressions this rule bans. Keeping
  warnings as warnings leaves room to fix them properly.
