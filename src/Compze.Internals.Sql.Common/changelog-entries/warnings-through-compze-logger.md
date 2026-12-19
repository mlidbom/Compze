- **Breaking: `SqlWarnings` is gone.** Compze.Internals.Sql writes its warnings through Compze.Internals.Logging's
  `CompzeLogger` again, as before 0.73.0-alpha, now that Logging moves with it into the fproj Compze.Internals: of a database
  call that took two seconds or more, and of a database process lock whose session ended before its hold released it.
