- **The entities of a `SelfGeneratingQueryModel` are compared by their class and id, no longer by reference:** by `Equals`,
  `==`, sets, dictionaries and `Contains`. If your code relies on two instances of one entity being different, use
  `ReferenceEquals`. An entity equals only itself until its created tevent has given it its id: comparing it with another
  entity of its class, or getting its hash code, throws.
