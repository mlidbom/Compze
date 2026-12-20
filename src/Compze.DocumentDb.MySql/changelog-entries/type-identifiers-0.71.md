- **Requires Compze.TypeIdentifiers 0.71.0-alpha (was 0.70.2-alpha), and Compze.Internals.TypeIdentifiers.Interning
  0.72.0-alpha (was 0.71.0-alpha),** where it uses the interner; the interner's SQL backends stay at 0.71.0-alpha. The
  interner requires the core's exact version, so an application that pins Compze.TypeIdentifiers or the interner
  raises the two together.
