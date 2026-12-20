- **Renamed for standard terms, with no change in behavior.** Replace each sname on the left with the one on the right:
  - `TeventStoreRegistrar.TeventStoreForFlexibleTesting(migrations, declare)` →
    `TeventStoreWithMigrations(getMigrations, declare)`. It is the registration for a tevent store with tevent
    migrations, in an application as in a specification.
  - `SelfGeneratingQueryModel.HandlesTevent(tevent)` → `CanApplyTevent(tevent)`
