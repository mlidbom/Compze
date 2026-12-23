- **Fixed: a failed tessage whose type was gone from the code could stop its endpoint, or prevent its failed tessages from
  being listed.** Compze.Tessaging's changelog says what changes. This package now requires
  Compze.Internals.TypeIdentifiers.Interning 0.75.0-alpha, which finds the last known name of such a type.
