- **Requires Compze.Abstractions 0.113.0-alpha (was 0.112.0-alpha), which changes how documents that derive from its
  `Entity<TEntity>` are compared:** by type and id, no longer by reference. Two instances of the same document, such as those
  that two sessions loaded, are now equal to `Equals`, `==`, sets, dictionaries and `Contains`, even when one has been changed
  since. If your code relies on them being different, use `ReferenceEquals`. What is stored is unchanged.
