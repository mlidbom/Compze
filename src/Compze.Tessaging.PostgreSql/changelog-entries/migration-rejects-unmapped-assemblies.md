- **A migration of a domain database's serialized data fails, changing nothing, when the database records the version of an
  assembly that the migration's container doesn't map.** The message names the assembly and says what to do. Before, the
  migration ignored it.
  - **When a build renames or removes an assembly, its deploy renames or removes the assembly's record:** see
    [When an assembly is renamed or removed](https://compze.net/docs/serialized-data/migrating-a-domain-database.html#when-an-assembly-is-renamed-or-removed).
  - An application's own containers use such a database as before.
- **Requires the Compze.Internals.Sql and Compze.Sql packages at 0.84.0-alpha, and Compze.SerializedData at 0.4.0-alpha.** Raise
  those that you pin together with Compze's.
