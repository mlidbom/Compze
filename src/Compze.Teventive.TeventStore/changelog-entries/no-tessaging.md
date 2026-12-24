- **Depends on Compze.Tessaging.Abstractions instead of Compze.Tessaging,** which it used nothing of. The store still publishes its
  taggregates' tevents through Tessaging, which the application composes. An application that got the Compze.Tessaging package only
  through this one must reference it itself.
