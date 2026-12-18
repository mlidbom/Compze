- **`ISerializationSamples.In(folder, assembliesOfTheStoredClasses, declareTypes)`:** samples of the classes your stores
  keep in the assemblies you name, which need declare no type ids. A consumer that stores only snapshots, and has no type
  map, no longer declares a type id strategy its production doesn't make just so the check finds its stored classes.
  `declareTypes` is needed only for stored values that carry a type id, such as a value behind an interface.
