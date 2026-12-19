- `SqlWarnings.WriteTo` says where Compze.Sql writes its warnings, for the whole process: of a database call that took two
  seconds or more, and of a database process lock whose session ended before its hold released it. Nowhere until something
  sets it: Compze's SQL backends point it at Compze's log as they register. The package no longer depends on
  Compze.Internals.Logging.
- No longer depends on Compze.Internals.SystemBX: it has its own copies of the helpers it used.
