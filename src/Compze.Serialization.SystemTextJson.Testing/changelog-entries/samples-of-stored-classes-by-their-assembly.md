- **Breaking: `ISerializationSamples.In` takes the assemblies of the stored classes,** and the type declarations only of
  what the samples hold with a type id: `In(folder, assembliesOfTheStoredClasses, declareTypes)`, where `declareTypes`
  may be left out. The type map no longer decides where the check looks for the classes your stores keep, so a consumer
  that stores only snapshots, and has no type map, declares no type id strategy its production doesn't make. Change the
  one line: `In("SerializationSamples", types => types.MapTypesFromAssemblyContaining<VocabNote>())` becomes
  `In("SerializationSamples", [typeof(VocabNote).Assembly], types => types.MapTypesFromAssemblyContaining<VocabNote>())`,
  or, with nothing to declare, `In("SerializationSamples", [typeof(VocabNote).Assembly])`.
- **`AssertEachReadsBack` fails for a stored member that no sample of its class holds a value in,** and names it. A
  member holding null, `Option<T>.None` or an array with no items guards nothing. One sample may leave a member empty
  where another of the same class fills it. A member added later fails the check until the value you list fills it.
