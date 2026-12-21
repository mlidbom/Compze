- **`ISerializationSamples.Tessage` takes an `IAtLeastOnceTessage`, and `AssertEachReadsBack` requires a value listed of
  each class that is one.** It took, and required, only `IExactlyOnceTessage`s, while an endpoint's inbox and outbox
  also store at-least-once tommands, and a migration of the domain database reads those too. So a member removed from
  one passed the check, and then stopped the migration.
  - Existing calls compile unchanged: every `IExactlyOnceTessage` is an `IAtLeastOnceTessage`.
  - The check now fails for each `IAtLeastOnceTommand` in the assemblies of the stored classes with no value listed.
    List one of each, and commit the samples the check stores.
  - The check looks only in the assemblies you name. Name each assembly that declares tommands your endpoints store.
