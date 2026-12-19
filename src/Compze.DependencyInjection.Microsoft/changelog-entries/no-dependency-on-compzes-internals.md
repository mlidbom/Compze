- **No longer depends on Compze.Internals.Logging or Compze.Internals.SystemBX.** It used nothing of the first, and has a
  copy of the one helper it used of the second. Code that used either package through this one references it directly.
