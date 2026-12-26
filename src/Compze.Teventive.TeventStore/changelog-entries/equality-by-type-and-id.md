- **A `SelfGeneratingQueryModel` and its entities are compared by type and id, no longer by reference:** by `Equals`, `==`,
  sets, dictionaries and `Contains`. If your code relies on two instances being different, use `ReferenceEquals`. An instance
  that has not yet applied its created tevent has no id, and equals only itself: comparing it with another instance of its
  type, or getting its hash code, throws.
