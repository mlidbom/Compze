---
name: type-identifiers-are-their-own-fproj
description: "The type identifiers are their own fproj since 2026-12-19, at mlidbom/Compze.TypeIdentifiers: the core with its analyzer, its DI sproj, and the interner with its SQL layers, renamed Compze.Internals.TypeIdentifiers.Interning.* since Compze 0.77.0-alpha; Compze takes them at three version properties; the Type ids page stayed on Compze's website"
metadata:
  type: project
---

The whole type identifiers family left Compze on 2026-12-19, on Magnus's go on topic 0635a9db89ed43b586e027df7590ec07
("Type identifiers: get the source out of Compze"): Compze.TypeIdentifiers with its analyzer and code fix,
Compze.TypeIdentifiers.DependencyInjection, Compze.TypeIdentifiers.Interning with its SQL Server, MySQL and PostgreSQL
layers, and Compze.TypeIdentifiers.Sql.*, the interner's own copies of Compze.Sql. `C-Export-ProjectsWithHistory` copied
them, with their specifications, history and release tags, into mlidbom/Compze.TypeIdentifiers, checked out at
`C:\Dev\Compze.TypeIdentifiers`. Its own fproj's head sets up its build, CI, publishing and releases.

**Why:** Magnus wanted it independent, with none of its complexity left in Compze: "The whole point is making it an
independent fproj". The couplings were cut first, in Compze, and released as 0.70.0-alpha.

**How to apply, from Compze's side:**
- **Compze takes the family's packages at three explicit versions** in `CompzePackagesFromOtherRepositories.props`:
  `CompzeTypeIdentifiersVersion` for the core, `CompzeTypeIdentifiersDependencyInjectionVersion` and
  `CompzeTypeIdentifiersInterningVersion`. Adopting a newer release is a Compze change.
- **Since Compze 0.77.0-alpha (2026-12-19) the interner is Compze.Internals.TypeIdentifiers.Interning,** with .MicrosoftSql,
  .MySql and .PostgreSql, built on Compze.Internals.Sql; its own copies of Compze.Sql (Compze.TypeIdentifiers.Sql.*) are
  gone. Compze's registrars register it on the domain database with `MsSqlTypeIdInterner()`, `MySqlTypeIdInterner()` and
  `PgSqlTypeIdInterner()`, from `Compze.Internals.TypeIdentifiers.Interning.<server>.Wiring`.
- **The core and the interner move together:** the core grants the interner internal access by its assembly's name, so
  core 0.70.2-alpha came with interning 0.71.0-alpha, and a consumer that pins the core raises it with the interner
  (topic a3422b06106248fba32a77b20346d69d).
- **The analyzer reaches Compze's projects through the package,** also transitively, as it does a consumer's.
- **The "Type ids" page stayed on compze.net,** in the website's own `src/Websites/Website/docs/`.
- **Work on the family belongs to its fproj.** A bug or a wish found from Compze goes to its head, never a change to the
  family from Compze.
- `dev_docs/type-identifiers-coupling-inventory.md` is the analysis the move followed.

Related: [[di-is-its-own-fproj]], [[dbpool-moves-to-its-own-fproj]], [[utilities-are-their-own-fproj]].
