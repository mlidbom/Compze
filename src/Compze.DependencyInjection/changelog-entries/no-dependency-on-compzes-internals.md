- **No longer depends on Compze.Internals.Logging or Compze.Internals.SystemBX.** It logged two lines, on cloning a
  container and on creating a child container's builder, which are gone, and it has copies of the few SystemBX helpers it
  used. Code that used either package through this one references it directly.
