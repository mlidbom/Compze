- The domain database serves the type-id interner as its `IMsSqlTypeIdInternerDatabase`, with the interner's tables in its schema,
  when a feature backend that stores type ids registers. The interner runs on copies of Compze.Sql of its own, which this package
  no longer grants its internals to.
