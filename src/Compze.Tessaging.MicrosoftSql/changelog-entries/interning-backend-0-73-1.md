- **Fixed: a process killed while it stored the id of a type new to the database could leave the id without the type's
  spelling.** An endpoint that received a tevent of that type then stopped, and stopped again after each start, with
  an exception saying that the type "is already recorded under interned id(s) …, but none of their stored spellings
  resolve in this deployment".
  The id and its spelling are now stored together or not at all. The fix is in
  Compze.Internals.TypeIdentifiers.Interning.MicrosoftSql 0.73.1-alpha, which this package now requires.
  - **Upgrading doesn't repair a database that already has such an id.** Two statements in the
    [interner backend's changelog](https://github.com/mlidbom/Compze.TypeIdentifiers/blob/Compze.Internals.TypeIdentifiers.Interning.MicrosoftSql/v0.73.1-alpha/src/Compze.Internals.TypeIdentifiers.Interning.MicrosoftSql/CHANGELOG.md#0731-alpha)
    delete it. Run them with every application that uses the database stopped.
